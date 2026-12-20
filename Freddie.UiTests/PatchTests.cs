using Freddie.App;
using Freddie.Audio;
using Freddie.Dsp;

static class PatchTests
{
    public static void Run()
    {
        var io = new MockAudio();
        using var session = new AudioSession(io, processing: ProcessingMode.SingleThread);
        var sound = new Settings(Gate: false, Comp: false, Amp: false, Output: 0);
        var controls = new Controls(sound, default, 440, false);
        // The new IR has 10 ms of leading silence. Its output can only be
        // nonzero on switch if it already contains the live bass history.
        var delayed = new float[481];
        delayed[^1] = .5f;
        session.PreparePatch(1, sound, delayed);
        session.PreparePatch(2, sound, [.75f]);
        session.PreparePatch(3, sound, [.375f]);
        session.PreparePatch(4, sound, [.625f]);
        session.Start(new(false, "bass", []), controls, [1]);
        Span<float> block = stackalloc float[128];
        for (int i = 0; i < 40; i++) { block.Fill(.5f); io.Process(block); }
        session.Change(controls with { Slot = 1 });
        block.Fill(.5f);
        io.Process(block);
        for (int i = 0; i < block.Length; i++)
        {
            double target = .5 - .25 * Math.Min(1, (i + 1) / 48.0);
            if (Math.Abs(block[i] - target) > 1e-6) throw new Exception($"Switch sample {i} was {block[i]}, expected {target}");
        }
        Console.WriteLine("PASS  warm IR responds at first sample of next block and reaches target in 48 samples at 48 kHz");
        // Reverse in the middle of a fade without dropping any active voice.
        session.Change(controls with { Slot = 2 });
        block.Fill(.5f); io.Process(block[..16]);
        float mid = block[15];
        session.Change(controls with { Slot = 1 });
        block.Fill(.5f); io.Process(block);
        if (!(block[0] < mid && block[0] > mid - .01 && block[47] == .25f)) throw new Exception("Rapid retarget failed.");
        Console.WriteLine("PASS  reversing during a patch transition preserves the intermediate gain");
        long before = 0;
        for (int i = 0; i < 1200; i++)
        {
            if (i == 200) before = GC.GetAllocatedBytesForCurrentThread();
            session.Change(controls with { Slot = 1 + i % 4 });
            block.Fill(.5f);
            io.Process(block);
            if (block[^1] != ((i % 4) switch { 0 => .25f, 1 => .375f, 2 => .1875f, _ => .3125f }))
                throw new Exception("Live patch lost or delayed");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0) throw new Exception($"Switches allocated {allocated} bytes");
        Console.WriteLine("PASS  1,000 four-way switches with zero managed allocation");
        session.Change(controls);
        block.Fill(.5f); io.Process(block);
        session.PreparePatch(1, new Settings(), []);
        io.Process(block);
        session.PreparePatch(1, sound, [.25f]);
        block.Fill(.5f); io.Process(block);
        session.Change(controls with { Slot = 1 });
        block.Fill(.5f); io.Process(block);
        if (block[^1] != .125f) throw new Exception("Reused slot retained old history");
        Console.WriteLine("PASS  clearing and reusing a slot replaces the old IR");
        // All three commands arrive between callbacks, while slot 1 is audible.
        session.PreparePatch(1, sound, []);
        session.PreparePatch(1, sound, [.875f]);
        session.Change(controls with { Slot = 1 });
        Span<Pitch> notes = stackalloc Pitch[6];
        for (int i = 0; i < 5; i++)
        {
            block.Fill(.5f); io.Process(block);
            session.Poll(notes);
        }
        if (block[^1] != .4375f) throw new Exception("Occupied slot could not be rearmed.");
        Console.WriteLine("PASS  rapid clear, replace and recall during playback");
        session.PreparePatch(2, sound, [.625f]);
        session.Change(controls with { Slot = 2 });
        block.Fill(.5f); io.Process(block);
        if (block[47] != .3125f) throw new Exception("Replacement used the manual IR fade.");
        Console.WriteLine("PASS  replacement of an inactive patch skips the manual cabinet transition");
        session.Change(controls with { Slot = 2, Sound = sound with { Output = -30 } });
        block.Fill(.5f); io.Process(block[..16]);
        session.Change(controls);
        block.Fill(.5f); io.Process(block);
        session.PreparePatch(2, sound, [.5f]);
        session.Change(controls with { Slot = 2 });
        block.Fill(.5f); io.Process(block);
        if (block[47] != .25f || block[^1] != .25f) throw new Exception("Stale gain ramp after replacing a slot.");
        Console.WriteLine("PASS  replacing a silent slot cancels its old gain movement");
    }

    public static void RenderDemo(string path)
    {
        var io = new MockAudio();
        using var session = new AudioSession(io, processing: ProcessingMode.SingleThread);
        var cabinet = Impulses.Studio(io.Rate);
        var clean = new Controls(FactoryPresets.Originals[0].Sound, default, 440, false);
        var drive = clean with { Sound = FactoryPresets.Originals[3].Sound, Slot = 2 };
        session.PreparePatch(2, drive.Sound, cabinet);
        session.Start(new(false, "bass", []), clean, cabinet);
        var riff = Demo.Generate(io.Rate);
        // Sixteenth notes at 96 bpm. The middle accent starts mid-note.
        int sixteenth = io.Rate * 60 / (96 * 4);
        for (int i = 0; i < riff.Length; i += 120)
        {
            double tick = (double)i / sixteenth;
            bool accent = tick is >= 5 and < 8 or >= 9 and < 11 or >= 20 and < 22 or >= 28 and < 30;
            session.Change(accent ? drive : clean);
            io.Process(riff.AsSpan(i, Math.Min(120, riff.Length - i)));
        }
        using var output = new WaveOutput(path, io.Rate);
        output.Write(riff);
    }
}
