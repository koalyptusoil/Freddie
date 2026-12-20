using Freddie.App;
using Freddie.Dsp;
using static Freddie.App.WorkerProtocol;

static class WorkerProtocolTests
{
    public static void Run()
    {
        var device = new MockAudio { Latency = new(.003, .005) };
        using var session = new AudioSession(device);
        using var input = new MemoryStream();
        using var output = new MemoryStream();
        var controls = new Controls(new Settings(), default, 440, false);

        // Exercise the command loop with the original byte codes independently
        // of the client. Only Start, PreparePatch and Poll acknowledge commands.
        input.WriteByte(0);
        WriteJson(input, new RouteOptions(false, "bass", ["left"]));
        Write(input, controls);
        SendIR(input, [1]);
        input.WriteByte(1);
        Write(input, controls with { Reference = 442 });
        input.WriteByte(2);
        SendIR(input, [.5f]);
        input.WriteByte(3);
        Write(input, 1);
        Write(input, controls.Sound);
        SendIR(input, []); // clearing a patch permits an empty impulse
        input.WriteByte(4);
        input.WriteByte(5);
        input.WriteByte(255); // no reads after Quit
        input.Position = 0;
        WorkerHost.Serve(input, output, session);
        output.Position = 0;
        CheckStatus(output);
        var ports = ReadJson<Ports>(output);
        if (ports.Rate != device.Rate || device.Input != "bass" || device.Sinks is not ["left"])
            throw new Exception("Worker setup or routing changed.");
        CheckStatus(output);
        CheckStatus(output);
        CheckStatus(output);
        var stats = Read<AudioStats>(output);
        if (stats.Failed || stats.LatencyMs != 8) throw new Exception("Worker session failed or lost driver latency.");
        for (int i = 0; i < 6; i++)
            if (Read<Pitch>(output) != default) throw new Exception("Tuner reported notes while off.");
        if (input.Position != input.Length - 1 || output.Position != output.Length)
            throw new Exception("Worker packet size changed.");
        Console.WriteLine("PASS  worker setup, command acknowledgements, six pitches and shutdown");

        RejectLength(0, false);
        RejectLength(2, true);
        Console.WriteLine("PASS  cabinet packets reject empty main and oversized patch impulses");
    }

    static void RejectLength(int length, bool allowEmpty)
    {
        using var pipe = new MemoryStream();
        Write(pipe, length);
        pipe.Position = 0;
        try { ReadIR(pipe, new float[1], allowEmpty); }
        catch (InvalidDataException) { return; }
        throw new Exception("Invalid cabinet size was accepted.");
    }
}
