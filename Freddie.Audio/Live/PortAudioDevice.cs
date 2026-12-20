using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Audio;

/// <summary>PortAudio v19 duplex adapter for WASAPI, ASIO and CoreAudio.
/// The dedicated audio worker owns the single PortAudio lifetime.</summary>
public sealed unsafe class PortAudioDevice : ILiveAudio
{
    const int Asio = 3, CoreAudio = 5, Wasapi = 13;
    const string Library = "portaudio";
    readonly record struct Channel(int Device, int Number, int Channels, double Latency, int Rate);
    readonly Dictionary<(string, string), Channel> inputs = [], outputs = [];
    readonly AudioConfig config;
    readonly Callback callback;
    readonly float[] capture = new float[65536], playback = new float[65536];
    AudioBlock? process;
    nint stream;
    WasapiShared? shared;
    public WindowsStreamInfo WindowsStream { get; private set; }
    public StreamLatency Latency { get; private set; }
    bool disposed;
    volatile bool failed;
    int frames, xruns, inputChannels, outputChannels, inputIndex, outputA, outputB;

    public AudioProfile[] Profiles { get; }
    public int Rate => config.Rate;
    public int BufferSize => shared?.Frames ?? Volatile.Read(ref frames);
    public int Xruns => shared?.Xruns ?? Volatile.Read(ref xruns);
    public bool Failed => shared?.Failed == true || failed || (stream != 0 && Pa_IsStreamActive(stream) != 1);
    public string[] Inputs => Profiles.FirstOrDefault(p => p.Name == config.Driver)?.Inputs ?? [];
    public string[] Outputs => Profiles.FirstOrDefault(p => p.Name == config.Driver)?.Outputs ?? [];

    public PortAudioDevice(AudioConfig config)
    {
        this.config = config;
        frames = config.Frames;
        callback = Render;
        Check(Pa_Initialize());
        try
        {
            int count = Pa_GetDeviceCount();
            Check(count);
            var sizes = new Dictionary<string, (int[] Sizes, int Preferred)>();
            for (int i = 0; i < count; i++)
            {
                var device = Pa_GetDeviceInfo(i);
                if (device == null) continue;
                var host = Pa_GetHostApiInfo(device->Host);
                if (host == null || host->Type is not (Asio or CoreAudio or Wasapi)) continue;
                string name = Marshal.PtrToStringUTF8(device->Name) ?? $"Device {i + 1}";
                string driver = host->Type switch { Asio => "ASIO · " + name, CoreAudio => AudioConfig.Mac, _ => AudioConfig.Windows };
                if (host->Type == Asio)
                {
                    if (PaAsio_GetAvailableBufferSizes(i, out int min, out int max, out int preferred, out int step) == 0)
                        sizes[driver] = (AsioSizes(min, max, preferred, step), preferred);
                    else sizes[driver] = ([], 0);
                }
                void Add(Dictionary<(string, string), Channel> table, int channels, double latency)
                {
                    for (int j = 0; j < channels; j++)
                    {
                        string label = $"{name}   ·   Ch {j + 1}";
                        if (table.ContainsKey((driver, label))) label = $"{label} ({i + 1})";
                        table[(driver, label)] = new(i, j, channels, latency, (int)device->DefaultRate);
                    }
                }
                Add(inputs, device->InputCount, device->LowIn);
                Add(outputs, device->OutputCount, device->LowOut);
            }
            Profiles = outputs.Keys.Select(k => k.Item1).Distinct().OrderBy(k => k.StartsWith("ASIO")).Select(driver =>
            {
                var sizesForDriver = sizes.GetValueOrDefault(driver, (AudioConfig.CommonSizes, 0));
                var ins = Channels(inputs, driver);
                var outs = Channels(outputs, driver);
                return new AudioProfile(driver, ins, outs, sizesForDriver.Item1, sizesForDriver.Item2,
                    driver == AudioConfig.Windows ? ins.Select(name => inputs[(driver, name)].Rate).ToArray() : null,
                    driver == AudioConfig.Windows ? outs.Select(name => outputs[(driver, name)].Rate).ToArray() : null);
            }).ToArray();
            if (Profiles.Length == 0) throw new IOException(Locale.Get("device.none"));
        }
        catch { Dispose(); throw; }
    }

    static string[] Channels(Dictionary<(string, string), Channel> table, string driver) =>
        table.Keys.Where(k => k.Item1 == driver).Select(k => k.Item2).ToArray();

    public static int[] AsioSizes(int min, int max, int preferred, int step)
    {
        if (min < 1 || max < min || max > 65536) return [];
        var sizes = new SortedSet<int>();
        if (step == -1)
        {
            for (int n = 1; n <= max; n *= 2) if (n >= min) sizes.Add(n);
        }
        else if (step > 0)
        {
            for (long n = min; n <= max; n += step)
                if ((max - min) / step <= 256 || n == min || n == max || AudioConfig.CommonSizes.Contains((int)n)) sizes.Add((int)n);
        }
        if (min == max) sizes.Add(min);
        if (preferred >= min && preferred <= max) sizes.Add(preferred);
        return sizes.ToArray();
    }

    public void Start(AudioBlock render, string? source, params string[] destinations)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (stream != 0 || shared != null) throw new InvalidOperationException(Locale.Get("device.open"));
        if (destinations.Length == 0) throw new IOException(Locale.Get("device.playback"));
        var profile = Profiles.FirstOrDefault(p => p.Name == config.Driver) ?? throw new IOException(Locale.Get("device.driver"));
        if (config.Frames != 0 && !profile.Sizes.Contains(config.Frames)) throw new IOException(Locale.Get("device.buffer"));
        Channel Lookup(Dictionary<(string, string), Channel> ports, string name) =>
            ports.TryGetValue((config.Driver, name), out var ch) ? ch : throw new IOException(Locale.Format("device.channel", name));
        var output = Lookup(outputs, destinations[0]);
        var other = Lookup(outputs, destinations[^1]);
        if (output.Device != other.Device) throw new IOException(Locale.Get("device.outputs"));
        var input = source == null ? default : Lookup(inputs, source);
        bool asio = config.Driver.StartsWith("ASIO");
        if (asio && source != null && input.Device != output.Device) throw new IOException(Locale.Get("device.duplex"));
        outputA = output.Number; outputB = other.Number; inputIndex = input.Number;
        inputChannels = source == null ? 0 : Math.Max(inputIndex + 1, Math.Min(2, input.Channels));
        outputChannels = Math.Max(Math.Max(outputA, outputB) + 1, Math.Min(2, output.Channels));
        int request = config.Frames == 0 && asio ? profile.Preferred : config.Frames;
        Params Parameters(Channel ch, int count) => new()
        {
            Device = ch.Device,
            Channels = count,
            Format = new CULong(1u),
            Latency = request > 0 ? request / (double)Rate : ch.Latency
        };
        var ip = Parameters(input, inputChannels);
        var op = Parameters(output, outputChannels);
        failed = false;
        if (config.Driver == AudioConfig.Windows)
        {
            if (!Enum.IsDefined(config.Mode)) throw new IOException(Locale.Get("device.invalidMode"));
            bool exclusive = config.Mode == WasapiMode.Exclusive;
            if (!exclusive && TryShared(render, source == null ? null : input.Device, output.Device)) return;
            // Both directions must use the same sharing policy. Never acquire
            // exclusive access as a fallback for a shared request or vice versa.
            var info = WasapiInfo.Create(exclusive);
            ip.HostInfo = op.HostInfo = (nint)(&info);
            if (exclusive)
            {
                try
                {
                    try { Open(render, ip, op, request); }
                    catch (IOException) when (inputChannels == 0)
                    {
                        // Some endpoints reject exclusive event-driven playback
                        // but accept the same access and format with polling.
                        info.Flags |= 1 << 3;
                        Open(render, ip, op, request);
                    }
                }
                catch (IOException e)
                {
                    throw new IOException(Locale.Format("device.exclusive", e.Message), e);
                }
                WindowsStream = new(WindowsPath.Exclusive);
            }
            else
            {
                try
                {
                    Open(render, ip, op, request);
                    WindowsStream = new(WindowsPath.SharedFallback);
                }
                catch (IOException)
                {
                    info.Flags |= 1 << 6; // paWinWasapiAutoConvert
                    Open(render, ip, op, request);
                    WindowsStream = new(WindowsPath.SharedConversion);
                }
            }
        }
        else Open(render, ip, op, request);
    }

    bool TryShared(AudioBlock render, int? input, int output)
    {
        try
        {
            string? source = input.HasValue ? WasapiClient.DeviceId(input.Value) : null;
            var native = new WasapiShared(config, render, source, inputIndex, WasapiClient.DeviceId(output),
                outputA, outputB, capture, playback);
            if (!native.TryStart()) { native.Dispose(); return false; }
            shared = native;
            WindowsStream = native.Info;
            Latency = native.Latency;
            return true;
        }
        catch (Exception e) when (e is IOException or COMException or EntryPointNotFoundException) { return false; }
    }

    // Matches the v19.7.0-devel Windows DLLs shipped in native/ (56 bytes
    // on x64/arm64). Windows unsigned long is 32 bits on both architectures.
    [StructLayout(LayoutKind.Sequential)]
    internal struct WasapiInfo
    {
        public uint Size, Host, Version, Flags, Mask;
        public nint HostOutput, HostInput;
        public int Priority, Category, Option;
        public static WasapiInfo Create(bool exclusive) => new()
        {
            Size = (uint)sizeof(WasapiInfo),
            Host = Wasapi,
            Version = 1,
            Flags = (1u << 4) | (exclusive ? 1u : 0u),
            Priority = 6 // Pro Audio
        };
    }

    void Open(AudioBlock render, Params ip, Params op, int request)
    {
        Check(Pa_IsFormatSupported(inputChannels == 0 ? null : &ip, &op, Rate));
        process = render;
        failed = false;
        System.Runtime.CompilerServices.RuntimeHelpers.PrepareDelegate(callback);
        Check(Pa_OpenStream(out var handle, inputChannels == 0 ? null : &ip, &op, Rate, new CULong((uint)request), default, callback, 0));
        stream = handle;
        try
        {
            Check(Pa_StartStream(stream));
            var info = Pa_GetStreamInfo(stream);
            if (info != null) Latency = new(info->InputLatency, info->OutputLatency);
        }
        catch { Stop(); throw; }
    }

    int Render(float* input, float* output, CULong length, nint time, CULong flags, nint user)
    {
        int n = (int)length.Value;
        if (output == null || n < 1 || n > capture.Length) { failed = true; return 2; }
        var dest = new Span<float>(output, n * outputChannels);
        try
        {
            Volatile.Write(ref frames, n);
            if ((flags.Value & 15) != 0) Interlocked.Increment(ref xruns);
            var mono = capture.AsSpan(0, n);
            if (input == null || inputChannels == 0) mono.Clear();
            else for (int i = 0; i < n; i++) mono[i] = input[i * inputChannels + inputIndex];
            process!(mono, playback.AsSpan(0, n));
            dest.Clear();
            for (int i = 0; i < n; i++) dest[i * outputChannels + outputA] = dest[i * outputChannels + outputB] = playback[i];
            return 0;
        }
        catch { failed = true; dest.Clear(); return 2; }
    }

    static void Check(int code)
    {
        if (code < 0) throw new IOException(Locale.Format("device.error", Marshal.PtrToStringUTF8(Pa_GetErrorText(code))));
    }

    public void Stop()
    {
        shared?.Dispose();
        shared = null;
        WindowsStream = default;
        Latency = default;
        if (stream == 0) return;
        Pa_AbortStream(stream); Pa_CloseStream(stream);
        stream = 0; process = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        Stop(); Pa_Terminate(); disposed = true;
        GC.KeepAlive(callback);
    }

    [StructLayout(LayoutKind.Sequential)] struct Host { public int Version, Type; }
    [StructLayout(LayoutKind.Sequential)]
    struct StreamInfo
    {
        public int Version;
        public double InputLatency, OutputLatency, SampleRate;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Device
    {
        public int Version;
        public nint Name;
        public int Host, InputCount, OutputCount;
        public double LowIn, LowOut, HighIn, HighOut, DefaultRate;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Params
    {
        public int Device, Channels;
        public CULong Format;
        public double Latency;
        public nint HostInfo;
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int Callback(float* input, float* output, CULong count, nint time, CULong flags, nint user);
    [DllImport(Library)] static extern int Pa_Initialize();
    [DllImport(Library)] static extern int Pa_Terminate();
    [DllImport(Library)] static extern int Pa_GetDeviceCount();
    [DllImport(Library)] static extern Device* Pa_GetDeviceInfo(int index);
    [DllImport(Library)] static extern Host* Pa_GetHostApiInfo(int index);
    [DllImport(Library)] static extern nint Pa_GetErrorText(int error);
    [DllImport(Library)] static extern int Pa_IsFormatSupported(Params* input, Params* output, double rate);
    [DllImport(Library)] static extern int Pa_OpenStream(out nint stream, Params* input, Params* output, double rate, CULong frames, CULong flags, Callback callback, nint user);
    [DllImport(Library)] static extern int Pa_StartStream(nint stream);
    [DllImport(Library)] static extern StreamInfo* Pa_GetStreamInfo(nint stream);
    [DllImport(Library)] static extern int Pa_IsStreamActive(nint stream);
    [DllImport(Library)] static extern int Pa_AbortStream(nint stream);
    [DllImport(Library)] static extern int Pa_CloseStream(nint stream);
    [DllImport(Library)] static extern int PaAsio_GetAvailableBufferSizes(int device, out int min, out int max, out int preferred, out int step);
}
