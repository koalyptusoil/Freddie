using System.Diagnostics;
using System.Runtime.InteropServices;
using Freddie.App;
using Freddie.Audio;
using Freddie.Dsp;

static class MulticoreTests
{
    const int Rate = 48000;

    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        Console.WriteLine("PASS  " + description);
    }

    public static void Run()
    {
        Check(PatchWorkers.Size(ProcessingMode.SingleThread, 32) == 0 &&
            PatchWorkers.Size(ProcessingMode.MultiCore, 1) == 0 &&
            PatchWorkers.Size(ProcessingMode.Auto, 2) == 0 &&
            PatchWorkers.Size(ProcessingMode.MultiCore, 2) == 1 &&
            PatchWorkers.Size(ProcessingMode.Auto, 12) == LiveMixer.Count, "patch thread limits follow the available CPUs");
        Check(PatchWorkers.Budget(ProcessingMode.Auto, 4, 2, 128, Rate) == 0 &&
            PatchWorkers.Budget(ProcessingMode.Auto, 4, 5, 32, Rate) == 0 &&
            PatchWorkers.Budget(ProcessingMode.Auto, 4, 5, 64, 96000) == 0 &&
            PatchWorkers.Budget(ProcessingMode.Auto, 4, 5, 64, Rate) == 4 &&
            PatchWorkers.Budget(ProcessingMode.MultiCore, 1, 5, 64, Rate) == 3 &&
            PatchWorkers.Budget(ProcessingMode.MultiCore, 4, 1, 128, Rate) == 0 &&
            PatchWorkers.Budget(ProcessingMode.MultiCore, 4, 5, 4097, Rate) == 0,
            "automatic thresholds, small CPU load sharing and oversized block fallback");
        if (Environment.ProcessorCount < 2) return;
        Compare();
        LateWorker();
    }

    // Simulate the time between device callbacks outside Render. Check every
    // output sample while switching, reversing fades and changing cabinets.
    static void Compare()
    {
        using var single = new LiveMixer(Rate, 4, ProcessingMode.SingleThread);
        using var multi = new LiveMixer(Rate, 4, ProcessingMode.MultiCore);
        var sounds = FactoryPresets.Originals.Select(p => p.Sound).ToArray();
        sounds[4] = sounds.Single(s => s.Di == DiModel.MeowglassBsebby);
        sounds[2] = sounds[2] with { Bdi = true, Eq = new() { Enabled = true, Band3 = new(370,.8,4) } };
        float[] delayed = new float[2071];
        delayed[653] = .47f;
        delayed[^1] = -.27f;
        float[] ir = Impulses.Studio(Rate);
        var mixers = new[] { single, multi };
        foreach (var mixer in mixers)
        {
            mixer.PrepareMain(sounds[0], ir);
            for (int n = 1; n <= 4; n++)
                mixer.Prepare(n, sounds[n], n % 2 == 0 ? ir : delayed);
            mixer.StartWorkers();
        }

        var random = new Random(1);
        var expected = new float[4097];
        var actual = new float[expected.Length];
        int[] sizes = [128, 128, 17, 1, 32, 64, 191, 513, 256, 96, 128, 128, 37, 13, 128];
        long allocated = 0, reported = 0;
        for (int i = 0; i < 600; i++)
        {
            int frames = i switch { 100 => 4096, 200 => 4097, _ => sizes[i % sizes.Length] };
            int slot = (i / 2) % 5;
            var control = new Controls(sounds[slot] with { Input = (i / 5) % 8 }, default, 440, false, slot, i / 7);
            foreach (var mixer in mixers)
            {
                if (i % 43 == 0) mixer.PrepareMain(sounds[0], i % 86 == 0 ? ir : delayed);
                if (i % 81 == 0) mixer.Prepare(3, sounds[3], []);
                if (i % 81 == 3) mixer.Prepare(3, sounds[3], i % 162 == 3 ? delayed : ir);
                mixer.Publish();
            }
            for (int j = 0; j < frames; j++)
                expected[j] = actual[j] = (float)(.6 * random.NextDouble() - .3);
            var a = expected.AsSpan(0, frames);
            var b = actual.AsSpan(0, frames);
            single.Render(a, a, control);
            long before = GC.GetAllocatedBytesForCurrentThread();
            multi.Render(b, b, control);
            var delta = GC.GetAllocatedBytesForCurrentThread() - before;
            if (delta != 0) Console.WriteLine($"Block {i}, callback {delta} B");
            if (i >= 50) allocated += delta;
            if (!MemoryMarshal.AsBytes(a).SequenceEqual(MemoryMarshal.AsBytes(b)))
                throw new Exception($"Parallel output differs on block {i}, slot {slot}, {frames} frames");
            long limit = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
            while (!multi.Idle)
            {
                if (Stopwatch.GetTimestamp() > limit) throw new Exception("Patch helper stalled.");
                Thread.Yield();
            }
            if (multi.Stats.Allocations != reported)
            {
                reported = multi.Stats.Allocations;
                Console.WriteLine($"Block {i}, helper {reported} B");
            }
        }
        var stats = multi.Stats;
        Check(stats.Completed > 0 && stats.Late == 0 && !stats.Failed && single.Stats == default,
            $"bit-identical parallel output across 600 variable-sized blocks and {stats.Completed} helper jobs");
        Check(allocated == 0 && stats.Allocations == 0, $"parallel managed allocation, callback {allocated} B, patch helpers {stats.Allocations} B");
    }

    static void WaitFor(PatchJob job)
    {
        if (!SpinWait.SpinUntil(() => job.IdleNow, 1000)) throw new Exception("Patch helper stalled.");
    }

    static void LateWorker()
    {
        using var mixer = new LiveMixer(Rate, 1, ProcessingMode.MultiCore);
        var sound = new Settings(Gate: false, Comp: false, Amp: false, Output: 0);
        var control = new Controls(sound, default, 440, false, 1);
        float[] delay = new float[129];
        delay[128] = .25f;
        mixer.PrepareMain(sound, [1]);
        mixer.Prepare(1, sound, delay);
        Span<float> samples = stackalloc float[128];
        samples.Fill(.5f);
        mixer.Render(samples, samples, control with { Slot = 0 });
        mixer.StartWorkers();

        // Pause exactly between claim and execution. No thread sleeps or
        // scheduler assumptions are needed to reproduce a preempted helper.
        mixer.Prepare(2, sound, [.5f]);
        var job = mixer.Job(1);
        job.Offer(samples, sound);
        if (!job.TryClaim()) throw new Exception("Test could not claim patch.");
        samples.Fill(.75f);
        mixer.Render(samples, samples, control);
        Check(samples[0] == .75f && samples[^1] == .75f && mixer.Stats.Deferred == 1,
            "an occupied silent chain cannot block the audible patch or expose old output");
        Check(mixer.Stats.Assigned == 1, "on-time patches still run in parallel while a sibling is delayed");
        WaitFor(mixer.Job(2));
        job.RunClaimed();
        samples.Fill(.5f);
        mixer.Render(samples, samples, control);
        Check(samples[47] == .1875f && mixer.Stats.Missed == 0,
            "previous input preserved through late recovery and recall on the next callback");
        WaitFor(mixer.Job(2));
        var queued = mixer.Job(0);
        queued.Offer(samples, sound);
        samples.Fill(.5f);
        mixer.Render(samples, samples, control with { Slot = 0 });
        Check(samples[47] == .5f && queued.IdleNow && mixer.Stats.Deferred == 1,
            "callback reclaims queued work without deferring a switch");

        WaitFor(mixer.Job(2));
        job.Offer(samples, sound);
        if (!job.TryClaim()) throw new Exception("Test could not claim patch.");
        mixer.Render(samples, samples, control with { Slot = 0 });
        WaitFor(mixer.Job(2));
        samples.Fill(.25f);
        mixer.Render(samples, samples, control with { Slot = 0 });
        WaitFor(mixer.Job(2));
        job.RunClaimed();
        mixer.Render(samples, samples, control);
        Check(samples[47] == .0625f && mixer.Stats.Missed == 1,
            "sustained worker starvation keeps the latest history block and reports the loss");
    }
}
