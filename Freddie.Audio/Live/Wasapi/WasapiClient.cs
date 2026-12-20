using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Audio;

// The Windows SDK contracts used here are IMMDevice(Enumerator) in mmdeviceapi.h
// and IAudioClient3 / IAudioRenderClient / IAudioCaptureClient in audioclient.h.
// Calling the small set of COM methods directly keeps the hot path blittable.
internal sealed unsafe class WasapiClient : IDisposable
{
    const int EventCallback = 0x40000;
    static readonly Guid FloatFormat = new("00000003-0000-0010-8000-00AA00389B71");
    static readonly Guid AudioClient3 = new("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42");
    static readonly Guid RenderClient = new("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");
    static readonly Guid CaptureClient = new("C8ADBD64-E71E-48A0-A4DE-185C395CD317");
    nint client, service;
    public int Channels { get; private set; }
    public int Period { get; private set; }
    public int Capacity { get; private set; }
    public double LatencySeconds { get; private set; }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct WaveFormat
    {
        public ushort Tag, Channels;
        public int Rate, BytesPerSecond;
        public ushort BlockAlign, Bits, Extra, ValidBits;
        public uint Mask;
        public Guid Format;
    }

    static nint Method(nint obj, int index) => (*(nint**)obj)[index];
    static void Release(nint obj)
    {
        if (obj != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Method(obj, 2))(obj);
    }
    static void Check(int hr)
    {
        if (hr < 0) throw new COMException(Locale.Get("wasapi.endpoint"), hr);
    }

    // GetIMMDevice is a borrowed PortAudio pointer. Copy just the ID on its
    // owning thread. All audio interfaces are acquired on the render thread.
    public static string DeviceId(int index)
    {
        if (PaWasapi_GetIMMDevice(index, out nint endpoint) != 0 || endpoint == 0)
            throw new IOException(Locale.Get("wasapi.unavailable"));
        nint id = 0;
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Method(endpoint, 5))(endpoint, &id));
        try { return Marshal.PtrToStringUni(id) ?? throw new IOException(Locale.Get("wasapi.missingId")); }
        finally { Marshal.FreeCoTaskMem(id); }
    }

    static nint FindDevice(string id)
    {
        Guid cls = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
        Guid iid = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
        Check(CoCreateInstance(in cls, 0, 1, in iid, out nint enumerator));
        try
        {
            nint endpoint = 0;
            fixed (char* text = id)
                Check(((delegate* unmanaged[Stdcall]<nint, char*, nint*, int>)Method(enumerator, 5))(enumerator, text, &endpoint));
            return endpoint;
        }
        finally { Release(enumerator); }
    }

    static nint Activate(nint endpoint)
    {
        nint result = 0;
        var iid = AudioClient3;
        Check(((delegate* unmanaged[Stdcall]<nint, Guid*, int, nint, nint*, int>)Method(endpoint, 3))(endpoint, &iid, 23, 0, &result));
        return result;
    }

    // Respect the device's period grid. A period already locked by another
    // application can be accepted even if our preferred period was refused.
    internal static int[] Periods(int request, int step, int min, int max, int normal, int current)
    {
        if (step < 1 || min < 1 || max < min || max > 65536 || request > max || step > max) return [];
        int goal = (Math.Max(min, request) + step - 1) / step * step;
        int[] choices = [goal, goal + step, goal + 2 * step, current, normal, max];
        return choices.Where(n => n >= min && n <= max && n % step == 0).Distinct()
            .OrderBy(n => n < goal).ThenBy(n => n).ToArray();
    }

    public WasapiClient(string id, AudioConfig config, int channel, nint renderEvent)
    {
        nint endpoint = FindDevice(id);
        WaveFormat* mix = null;
        WaveFormat* running = null;
        try
        {
            client = Activate(endpoint);
            Check(((delegate* unmanaged[Stdcall]<nint, WaveFormat**, int>)Method(client, 8))(client, &mix));
            if (mix->Rate != config.Rate || mix->Bits != 32 || mix->BlockAlign != 4 * mix->Channels ||
                channel >= mix->Channels || (mix->Tag != 3 && !(mix->Tag == 0xfffe && mix->Extra >= 22 && mix->Format == FloatFormat)))
                throw new IOException(Locale.Get("wasapi.conversion"));
            Channels = mix->Channels;
            int normal, step, min, max, current = 0;
            Check(((delegate* unmanaged[Stdcall]<nint, WaveFormat*, int*, int*, int*, int*, int>)Method(client, 18))
                (client, mix, &normal, &step, &min, &max));
            if (((delegate* unmanaged[Stdcall]<nint, WaveFormat**, int*, int>)Method(client, 19))(client, &running, &current) < 0)
                current = 0;
            bool output = renderEvent != 0;
            foreach (int frames in Periods(config.Frames, step, min, max, normal, current))
            {
                if (client == 0) client = Activate(endpoint);
                int hr = ((delegate* unmanaged[Stdcall]<nint, int, int, WaveFormat*, nint, int>)Method(client, 20))
                    (client, output ? EventCallback : 0, frames, mix, 0);
                if (hr >= 0) { Period = frames; break; }
                Release(client);
                client = 0;
            }
            if (Period == 0) throw new IOException(Locale.Get("wasapi.period"));
            if (output)
                Check(((delegate* unmanaged[Stdcall]<nint, nint, int>)Method(client, 13))(client, renderEvent));
            int capacity;
            Check(((delegate* unmanaged[Stdcall]<nint, int*, int>)Method(client, 4))(client, &capacity));
            if (capacity < Period || capacity > 65536) throw new IOException(Locale.Get("wasapi.buffer"));
            Capacity = capacity;
            // IAudioClient::GetStreamLatency reports a maximum in 100 ns
            // units. Missing telemetry must not prevent starting a stream.
            long ticks = 0;
            if (((delegate* unmanaged[Stdcall]<nint, long*, int>)Method(client, 5))(client, &ticks) >= 0)
                LatencySeconds = ticks / (double)TimeSpan.TicksPerSecond;
            // The engine may retain another stream's active period, even if
            // InitializeSharedAudioStream accepted our format and request.
            Marshal.FreeCoTaskMem((nint)running);
            running = null;
            if (((delegate* unmanaged[Stdcall]<nint, WaveFormat**, int*, int>)Method(client, 19))(client, &running, &current) >= 0 &&
                current > 0 && current <= capacity) Period = current;
            var serviceId = output ? RenderClient : CaptureClient;
            nint result = 0;
            Check(((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Method(client, 14))(client, &serviceId, &result));
            service = result;
        }
        catch { Dispose(); throw; }
        finally
        {
            Marshal.FreeCoTaskMem((nint)mix);
            Marshal.FreeCoTaskMem((nint)running);
            Release(endpoint);
        }
    }

    public void Start() => Check(((delegate* unmanaged[Stdcall]<nint, int>)Method(client, 10))(client));
    public int Padding()
    {
        int frames;
        Check(((delegate* unmanaged[Stdcall]<nint, int*, int>)Method(client, 6))(client, &frames));
        return frames;
    }

    public int Capture(out float* data, out int flags)
    {
        int frames = 0, status = 0;
        float* buffer = null;
        Check(((delegate* unmanaged[Stdcall]<nint, float**, int*, int*, nint, nint, int>)Method(service, 3))
            (service, &buffer, &frames, &status, 0, 0));
        data = buffer; flags = status;
        return frames;
    }
    public void ReleaseCapture(int frames) =>
        Check(((delegate* unmanaged[Stdcall]<nint, int, int>)Method(service, 4))(service, frames));

    public Span<float> Output(int frames)
    {
        float* data;
        Check(((delegate* unmanaged[Stdcall]<nint, int, float**, int>)Method(service, 3))(service, frames, &data));
        return new Span<float>(data, frames * Channels);
    }
    public void ReleaseOutput(int frames) =>
        Check(((delegate* unmanaged[Stdcall]<nint, int, int, int>)Method(service, 4))(service, frames, 0));

    public void Dispose()
    {
        if (client != 0 && service != 0) ((delegate* unmanaged[Stdcall]<nint, int>)Method(client, 11))(client);
        Release(service); service = 0;
        Release(client); client = 0;
    }

    [DllImport("portaudio")] static extern int PaWasapi_GetIMMDevice(int device, out nint endpoint);
    [DllImport("ole32")] static extern int CoCreateInstance(in Guid cls, nint outer, int context, in Guid iid, out nint value);
}
