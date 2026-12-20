using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;
using static Freddie.App.WorkerProtocol;

namespace Freddie.App;

// Anonymous pipes are used only for control and metering. Audio stays inside
// the worker, synchronously clocked by the selected device, with no extra FIFO.
// Both processes run the exact same build. Struct packets are process-local
// protocol details, never the on-disk preset format.
sealed class Worker : IAudioSession
{
    readonly Process child;
    readonly Stream send, receive;
    public Ports Ports { get; }
    bool disposed;

    public Worker(AudioConfig? settings = null)
    {
        var exe = Environment.ProcessPath ?? throw new IOException(Locale.Get("engine.noExecutable"));
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        start.ArgumentList.Add(Argument);
        start.Environment["DOTNET_TieredCompilation"] = "0";
        var config = settings ?? PresetLibrary.WorkerAudio();
        start.Environment[Configuration] = JsonSerializer.Serialize(config);
        if (OperatingSystem.IsLinux())
        {
            if (config.Frames == 0) start.Environment.Remove("PIPEWIRE_LATENCY");
            else start.Environment["PIPEWIRE_LATENCY"] = $"{config.Frames}/{config.Rate}";
        }
        child = Process.Start(start) ?? throw new IOException(Locale.Get("engine.startWorker"));
        send = child.StandardInput.BaseStream;
        receive = child.StandardOutput.BaseStream;
        try
        {
            CheckStatus(receive);
            Ports = ReadJson<Ports>(receive);
        }
        catch { Dispose(); throw; }
    }

    public void Start(RouteOptions route, Controls controls, ReadOnlySpan<float> ir)
    {
        Write(send, Op.Start);
        WriteJson(send, route);
        Write(send, controls);
        SendIR(send, ir);
        CheckStatus(receive);
    }

    public void Change(Controls controls)
    {
        Write(send, Op.Change);
        Write(send, controls);
        send.Flush();
    }

    public void PreparePatch(int slot, Settings sound, ReadOnlySpan<float> ir)
    {
        Write(send, Op.PreparePatch);
        Write(send, slot);
        Write(send, sound);
        SendIR(send, ir);
        CheckStatus(receive);
    }

    public void Cabinet(ReadOnlySpan<float> ir)
    {
        Write(send, Op.Cabinet);
        SendIR(send, ir);
    }

    public AudioStats Poll(Span<Pitch> notes)
    {
        Write(send, Op.Poll);
        send.Flush();
        CheckStatus(receive);
        var stats = Read<AudioStats>(receive);
        receive.ReadExactly(MemoryMarshal.AsBytes(notes[..TuningNotes.Capacity]));
        return stats;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try
        {
            try { Write(send, Op.Quit); send.Flush(); }
            catch (IOException) { }
            send.Close();
            if (!child.WaitForExit(2000)) { child.Kill(); child.WaitForExit(); }
        }
        finally { receive.Dispose(); child.Dispose(); }
    }
}
