using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Audio;

/// <summary>PipeWire JACK compatibility client. No implicit microphone or speaker links.</summary>
public sealed unsafe class PipeWireJack : ILiveAudio
{
    const string Library = "libjack.so.0", Audio = "32 bit float mono audio";
    const uint Input = 1, Output = 2;
    readonly Process callback;
    readonly Shutdown shutdown;
    readonly Xrun onXrun;
    int xruns;
    public int Xruns => Volatile.Read(ref xruns);
    readonly nint input, output;
    nint client;
    AudioBlock? process;
    volatile bool failed, lost;
    public bool Failed => failed || lost;
    public int Rate { get; }
    public int BufferSize => (int)jack_get_buffer_size(client);
    // Queried by the control thread so manual graph changes are reflected
    // without doing any port queries inside Render.
    public StreamLatency Latency => process == null || lost ? default :
        new(PortSeconds(input, LatencyMode.Capture), PortSeconds(output, LatencyMode.Playback));

    double PortSeconds(nint port, LatencyMode mode)
    {
        if (jack_port_connected(port) <= 0) return 0;
        jack_port_get_latency_range(port, mode, out var range);
        return range.Max / (double)Rate;
    }

    public string[] Inputs => Ports(Output);
    public string[] Outputs => Ports(Input);
    public string InputName => Name(input);
    public string OutputName => Name(output);
    static string Name(nint port) => Marshal.PtrToStringUTF8(jack_port_name(port))!;

    public PipeWireJack()
    {
        callback = Render;
        shutdown = _ => lost = true;
        onXrun = _ => { Interlocked.Increment(ref xruns); return 0; };
        client = jack_client_open("Freddie", 1, out uint status);
        if (client == 0) throw new IOException(Locale.Format("jack.open", status));
        try
        {
            Rate = (int)jack_get_sample_rate(client);
            input = jack_port_register(client, "bass", Audio, Input, 0);
            output = jack_port_register(client, "amp", Audio, Output, 0);
            if (input == 0 || output == 0 || jack_set_process_callback(client, callback, 0) != 0)
                throw new IOException(Locale.Get("jack.ports"));
            if (jack_set_xrun_callback(client, onXrun, 0) != 0)
                throw new IOException(Locale.Get("jack.xrun"));
            jack_on_shutdown(client, shutdown, 0);
        }
        catch { Dispose(); throw; }
    }

    string[] Ports(uint flags)
    {
        var ports = jack_get_ports(client, 0, Audio, flags);
        if (ports == null) return [];
        try
        {
            List<string> list = [];
            for (int i = 0; ports[i] != 0; i++)
            {
                string name = Marshal.PtrToStringUTF8(ports[i])!;
                if (name != InputName && name != OutputName) list.Add(name);
            }
            return list.ToArray();
        }
        finally { jack_free((nint)ports); }
    }

    public void Start(AudioBlock render, string? source, params string[] destinations)
    {
        ObjectDisposedException.ThrowIf(client == 0, this);
        if (process != null || lost) throw new InvalidOperationException(Locale.Get("jack.unavailable"));
        System.Runtime.CompilerServices.RuntimeHelpers.PrepareDelegate(callback);
        System.Runtime.CompilerServices.RuntimeHelpers.PrepareDelegate(onXrun);
        process = render;
        failed = false;
        if (jack_activate(client) != 0)
        {
            process = null;
            throw new IOException(Locale.Get("jack.activate"));
        }
        try
        {
            if (source != null) Connect(source, InputName);
            foreach (var sink in destinations.Distinct()) Connect(OutputName, sink);
        }
        catch { Stop(); throw; }
    }

    void Connect(string from, string to)
    {
        if (jack_connect(client, from, to) != 0)
            throw new IOException(Locale.Format("jack.route", from, to));
    }

    int Render(uint count, nint arg)
    {
        var sink = new Span<float>(jack_port_get_buffer(output, count), (int)count);
        try
        {
            if (failed || jack_get_sample_rate(client) != Rate) { failed = true; sink.Clear(); }
            else process!(new ReadOnlySpan<float>(jack_port_get_buffer(input, count), (int)count), sink);
        }
        catch { failed = true; sink.Clear(); }
        return 0;
    }

    public void Stop()
    {
        if (process == null) return;
        if (!lost) jack_deactivate(client);
        process = null;
    }

    public void Dispose()
    {
        if (client == 0) return;
        Stop();
        jack_client_close(client);
        client = 0;
        GC.KeepAlive(callback);
        GC.KeepAlive(shutdown);
        GC.KeepAlive(onXrun);
    }

    delegate int Process(uint count, nint arg);
    delegate void Shutdown(nint arg);
    delegate int Xrun(nint arg);
    enum LatencyMode { Capture, Playback }
    [StructLayout(LayoutKind.Sequential)] struct LatencyRange { public uint Min, Max; }
    [DllImport(Library)] static extern int jack_port_connected(nint port);
    [DllImport(Library)] static extern void jack_port_get_latency_range(nint port, LatencyMode mode, out LatencyRange range);
    [DllImport(Library)] static extern int jack_set_xrun_callback(nint client, Xrun callback, nint arg);
    [DllImport(Library)] static extern nint jack_client_open(string name, uint options, out uint status);
    [DllImport(Library)] static extern int jack_client_close(nint client);
    [DllImport(Library)] static extern uint jack_get_sample_rate(nint client);
    [DllImport(Library)] static extern uint jack_get_buffer_size(nint client);
    [DllImport(Library)] static extern int jack_set_process_callback(nint client, Process callback, nint arg);
    [DllImport(Library)] static extern void jack_on_shutdown(nint client, Shutdown callback, nint arg);
    [DllImport(Library)] static extern nint jack_port_register(nint client, string name, string type, nuint flags, nuint size);
    [DllImport(Library)] static extern nint jack_port_name(nint port);
    [DllImport(Library)] static extern nint* jack_get_ports(nint client, nint match, string type, nuint flags);
    [DllImport(Library)] static extern void jack_free(nint ptr);
    [DllImport(Library)] static extern void* jack_port_get_buffer(nint port, uint frames);
    [DllImport(Library)] static extern int jack_activate(nint client);
    [DllImport(Library)] static extern int jack_deactivate(nint client);
    [DllImport(Library)] static extern int jack_connect(nint client, string from, string to);
}
