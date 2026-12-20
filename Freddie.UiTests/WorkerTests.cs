using Freddie.App;
using Freddie.Audio;
using Freddie.Dsp;

static class WorkerTests
{
    public static void Allocation()
    {
        var audio = new MockAudio();
        using var engine = new AudioSession(audio);
        var controls = new Controls(new Settings(Drive: true, Bdi: true), default, 440, false);
        float[] a = Impulses.Studio(audio.Rate), b = [.5f];
        var signal = Demo.Generate(audio.Rate);
        engine.Start(new(false, "bass", []), controls, a);
        Span<Pitch> notes = stackalloc Pitch[6];
        Span<float> block = stackalloc float[128];
        long before = 0;
        for (int i = 0; i < 2000; i++)
        {
            if (i == 500) before = GC.GetAllocatedBytesForCurrentThread();
            if (i % 6 == 0) engine.Cabinet(i % 12 == 0 ? a : b);
            engine.Change(controls with { Sound = controls.Sound with {
                Designer = new CabDesign(Enabled: true, Dual: true, Dynamics: (i % 50) / 50.0),
                Di = (DiModel)(i / 9 % 2), Bsebby = new(Drive: i % 100 / 100.0, Attack: (Voicing)(i / 7 % 3)),
                Input = i % 49 - 24, Gain = i % 12, Eq = new() { Enabled = true, Band3 = new(100 + i, .9, 6) } },
                Tuning = (i / 200) % 2 == 0 ? TuningNotes.From(BassTuning.Tunings[2]) : default });
            signal.AsSpan(i, 128).CopyTo(block);
            audio.Process(block);
            if (i % 10 == 0) engine.Poll(notes);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0) throw new Exception($"Hot paths allocated {allocated} B during control changes");
        Console.WriteLine("PASS  zero managed allocations during active effects, EQ sweeps, knob changes, speaker dynamics, tuning and rapid IR swaps");
    }

    public static void Sizes()
    {
        Span<Pitch> notes = stackalloc Pitch[6];
        foreach (int request in new[] { 64, 256, 512, 0 })
        {
            using var worker = new Worker(new AudioConfig(AudioConfig.PipeWire, request, 48000));
            worker.Start(new(false, null, []), new(new(), default, 440, false), [1]);
            Thread.Sleep(450);
            var stats = worker.Poll(notes);
            if (stats.Failed || stats.Calls == 0 || stats.Frames == 0 || stats.Allocations != 0) throw new Exception($"Failed size test {stats}");
            Console.WriteLine($"PipeWire requested {request}, observed {stats.Frames} samples");
        }
    }

    public static void Loopback()
    {
        using var source = new PipeWireJack();
        using var receiver = new PipeWireJack();
        using var worker = new Worker(PresetLibrary.WorkerAudio() with { Processing = ProcessingMode.MultiCore });
        var sound = new Settings(Gate: false, Comp: false, Amp: false, Output: 0);
        int flowing = 0, attenuated = 0, limited = 0, recalled = 0;
        source.Start((_, o) => o.Fill(.25f), null);
        receiver.Start((i, o) =>
        {
            o.Clear();
            if (i[^1] == .0625f) Interlocked.Increment(ref recalled);
            if (i[^1] == 1) Interlocked.Increment(ref limited);
            if (i[^1] == .25f) Interlocked.Increment(ref flowing);
            if (Math.Abs(i[^1] - .125f) < .00001f) Interlocked.Increment(ref attenuated);
        }, null);
        worker.Start(new(false, source.OutputName, [receiver.InputName]), new(sound, default, 440, false), [1]);
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref flowing) > 10, 4000))
            throw new Exception("No worker signal in loopback");
        worker.PreparePatch(1, sound, [.5f]);
        worker.PreparePatch(2, sound, [.25f]);
        worker.Change(new(sound, default, 440, false, 2));
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref recalled) > 10, 4000))
            throw new Exception("Worker did not recall the preloaded cabinet.");
        var prior = Volatile.Read(ref flowing);
        worker.Change(new(sound, default, 440, false));
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref flowing) > prior + 10, 4000))
            throw new Exception("Worker did not return from the held patch.");
        Console.WriteLine("PASS  live patch switch and return with distinct IRs on the same stream");
        var eq = new EqSettings { Enabled = true, Band2 = new(100, .707, -20 * Math.Log10(2), EqShape.LowShelf) };
        worker.Change(new(sound with { Eq = eq }, default, 440, false));
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref attenuated) > 10, 4000))
            throw new Exception("Worker did not apply low shelf");
        Console.WriteLine("PASS  live post EQ low shelf halves the loopback level");
        worker.Change(new(sound with { Input = 18 }, default, 440, false));
        if (!SpinWait.SpinUntil(() => Volatile.Read(ref limited) > 10, 4000))
            throw new Exception("Live limiter failed to hold 0 dBFS");
        var peak = worker.Poll(stackalloc Pitch[6]);
        if (!peak.LimiterLight || peak.InputPeak <= 1 || peak.OutputPeak != 1)
            throw new Exception($"Invalid output metering {peak}");
        Console.WriteLine("PASS  live input gain → limiter → 0 dBFS output and LIM signal");
        worker.Cabinet([.5f]);
        worker.Change(new(sound with { Bdi = true }, TuningNotes.From(BassTuning.Tunings[2]), 440, true));
        Span<Pitch> notes = stackalloc Pitch[6];
        var stats = worker.Poll(notes);
        if (stats.Failed || !stats.Protected || stats.Collections != 0 || stats.Allocations != 0)
            throw new Exception($"Unexpected worker counters {stats}");
        if (stats.Patches.Failed || stats.Patches.Allocations != 0 || stats.Patches.Deferred != 0 ||
            (Environment.ProcessorCount > 1 && stats.Patches.Completed == 0))
            throw new Exception($"Unexpected patch worker counters {stats.Patches}");
        Console.WriteLine($"PASS  {stats.Patches.Completed} background blocks in a separate audio process");
        Console.WriteLine($"PASS  live input → separate worker → isolated JACK receiver, {stats.Frames} frames");
    }
}
