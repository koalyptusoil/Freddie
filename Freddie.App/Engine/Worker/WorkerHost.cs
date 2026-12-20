using System.Runtime.InteropServices;
using System.Text.Json;
using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;
using static Freddie.App.WorkerProtocol;

namespace Freddie.App;

// Process lifetime and native device selection stay outside the protocol loop.
static class WorkerHost
{
    public static int Run()
    {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        try
        {
            var config = JsonSerializer.Deserialize<AudioConfig>(Environment.GetEnvironmentVariable(Configuration) ?? "null")
                ?? throw new IOException(Locale.Get("engine.missingConfig"));
            ILiveAudio adapter = OperatingSystem.IsLinux() ? new PipeWireJack() : new PortAudioDevice(config);
            using var session = new AudioSession(adapter, config, isolated: true);
            Serve(input, output, session);
            return 0;
        }
        catch (Exception e)
        {
            try
            {
                Write(output, (byte)1);
                WriteJson(output, e is DllNotFoundException ? (OperatingSystem.IsLinux() ? Locale.Get("engine.pipeWire") : Locale.Get("engine.portAudio")) : e.Message);
                output.Flush();
            }
            catch (IOException) { }
            return 1;
        }
    }

    internal static void Serve(Stream input, Stream output, IAudioSession session)
    {
        Write(output, (byte)0);
        WriteJson(output, session.Ports);
        output.Flush();
        var buffer = new float[session.Ports.Rate];
        Span<Pitch> notes = stackalloc Pitch[TuningNotes.Capacity];
        Span<byte> command = stackalloc byte[1];
        // Losing the parent closes stdin and releases the device.
        while (input.Read(command) != 0)
        {
            switch ((Op)command[0])
            {
                case Op.Start:
                    var route = ReadJson<RouteOptions>(input);
                    var controls = Read<Controls>(input);
                    session.Start(route, controls, ReadIR(input, buffer));
                    Write(output, (byte)0);
                    output.Flush();
                    break;
                case Op.Change: session.Change(Read<Controls>(input)); break;
                case Op.Cabinet: session.Cabinet(ReadIR(input, buffer)); break;
                case Op.PreparePatch:
                    session.PreparePatch(Read<int>(input), Read<Settings>(input), ReadIR(input, buffer, allowEmpty: true));
                    Write(output, (byte)0);
                    output.Flush();
                    break;
                case Op.Poll:
                    var stats = session.Poll(notes);
                    Write(output, (byte)0);
                    Write(output, stats);
                    output.Write(MemoryMarshal.AsBytes(notes));
                    output.Flush();
                    break;
                case Op.Quit: return;
                default: throw new InvalidDataException(Locale.Get("engine.unknownCommand"));
            }
        }
    }
}
