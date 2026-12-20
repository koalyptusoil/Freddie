using System.Diagnostics;
using Freddie.Dsp;
using Freddie.Audio;
using Freddie.Localization;

namespace Freddie.App;

// Uses the real worker path with synthetic input and no hardware connections.
static class AudioStress
{
    public static int Run(int seconds, ProcessingMode? mode = null)
    {
        var audio = PresetLibrary.WorkerAudio();
        if (mode != null) audio = audio with { Processing = mode.Value };
        using var worker = new Worker(audio);
        int rate = worker.Ports.Rate;
        var a = Impulses.Studio(rate);
        var b = new float[rate];
        a.CopyTo(b, 0);
        b[^1] = .01f;
        var eq = new EqSettings { Enabled = true };
        for (int band = 0; band < 8; band++)
            eq = eq.WithBand(band, eq[band] with { Enabled = true, Gain = band % 2 == 0 ? 3 : -3 });
        var sound = new Settings(Bdi: true, Drive: true) { Eq = eq };
        for (int slot = 1; slot <= LiveMixer.Count; slot++)
            worker.PreparePatch(slot, FactoryPresets.Originals[slot - 1].Sound, a);
        worker.Start(new(true, null, []), new(sound, default, 440, false), a);
        Span<Pitch> pitches = stackalloc Pitch[TuningNotes.Capacity];
        var timer = Stopwatch.StartNew();
        AudioStats stats = default;
        int i = 0, notes = 0;
        var tunings = BassTuning.Tunings.Prepend(new BassTuning("C Standard", 24, 29, 34, 39))
            .Select(TuningNotes.From).ToArray();
        bool audible = false, limited = false;
        long warmBytes = 0;
        int initial = GC.CollectionCount(2);
        while (timer.Elapsed.TotalSeconds < seconds)
        {
            // Intentional pressure confined to the controller process.
            var junk = new byte[256 * 1024];
            junk.AsSpan().Fill(1);
            if (i % 10 == 0) GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            var tuning = (i / 60) % 2 == 0 ? tunings[(i / 120) % tunings.Length] : default;
            bool hot = i % 100 < 40;
            var update = sound with
            {
                Drive = i % 2 == 0,
                Bdi = i % 3 != 0,
                Di = i / 8 % 2 == 0 ? DiModel.Bdi21 : DiModel.MeowglassBsebby,
                Bsebby = new(Drive: i % 100 / 100.0, Attack: (Voicing)(i / 5 % 3), Grunt: (Voicing)(i / 11 % 3)),
                Output = hot ? 12 : -6,
                Input = 24 * Math.Sin(.08 * i),
                Gain = 3 * Math.Sin(.05 * i),
                Eq = eq with { Band3 = new(220 + i % 250, 1, -3), Trim = hot ? 24 : 0 }
            };
            worker.Change(new(update, tuning, 440, tuning != default, i % (LiveMixer.Count + 1)));
            if (i % 21 == 0) worker.Cabinet(i % 2 == 0 ? a : b);
            stats = worker.Poll(pitches);
            for (int j = 0; j < pitches.Length; j++) if (pitches[j].Detected) { notes++; break; }
            audible |= stats.OutputPeak > .001;
            limited |= stats.LimiterLight;
            if (i == 80) warmBytes = stats.WorkerBytes;
            i++;
            Thread.Sleep(15);
        }
        Console.WriteLine(Locale.Format("stress.activity", rate, stats.Frames, stats.Calls, i, notes));
        Console.WriteLine(Locale.Format("stress.limiter", limited));
        Console.WriteLine(Locale.Format("stress.collections", GC.CollectionCount(2) - initial, stats.Collections, stats.Protected));
        Console.WriteLine(Locale.Format("stress.allocation", stats.Allocations, stats.WorkerBytes, stats.WorkerBytes - warmBytes));
        var jobs = stats.Patches;
        Console.WriteLine(Locale.Format("stress.workers", audio.Processing, jobs.Helpers, jobs.Completed, jobs.Allocations, jobs.Late, jobs.Deferred, jobs.Missed, jobs.Failed));
        Console.WriteLine(Locale.Format("stress.mean", 1000.0 * stats.TotalTicks / Stopwatch.Frequency / Math.Max(stats.Calls, 1)));
        Console.WriteLine(Locale.Format("stress.worst", 1000.0 * stats.WorstTicks / Stopwatch.Frequency, 1000.0 * stats.Frames / rate, stats.Overruns, stats.Xruns));
        return !stats.Failed && stats.Protected && stats.Collections == 0 && stats.Allocations == 0 &&
            !jobs.Failed && jobs.Allocations == 0 && jobs.Deferred == 0 && jobs.Missed == 0 &&
            stats.Calls > 10 && audible && notes > 0 && stats.Overruns == 0 && stats.Xruns == 0 ? 0 : 1;
    }
}
