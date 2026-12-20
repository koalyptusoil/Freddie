using System.Diagnostics;
using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// Repeatable CPU check for systems without JACK, an audio interface or
// development tools. Run the real mixer in series so no helper time is hidden.
static class AudioBenchmark
{
    const int Rate = 48000;

    public static int Run(int frames)
    {
        if (frames is < 32 or > 4096)
            throw new ArgumentOutOfRangeException(nameof(frames), Locale.Get("benchmark.frames"));
        var demo = Demo.Generate(Rate);
        var cabinet = Impulses.Studio(Rate);
        var eq = new EqSettings { Enabled = true };
        for (int i = 0; i < 8; i++)
            eq = eq.WithBand(i, eq[i] with { Enabled = true, Gain = i % 2 == 0 ? 3 : -3 });
        var bdi = new Settings(Bdi: true, Drive: true) { Eq = eq };
        var meow = bdi with { Di = DiModel.MeowglassBsebby };

        Console.WriteLine(Locale.Format("benchmark.header", Rate, frames, 1000.0 * frames / Rate, Oversampling.Resolve(Rate, 0)));
        Console.WriteLine(Locale.Get("benchmark.description"));
        Console.WriteLine(Locale.Get("benchmark.columns"));
        Measure(Locale.Get("preset.studioClean"), [new()]);
        Measure(Locale.Get("benchmark.bdiDrive"), [bdi]);
        Measure(Locale.Get("benchmark.meowDrive"), [meow]);
        Measure(Locale.Get("benchmark.liveSlots"), [new(), FactoryPresets.Originals[1].Sound, FactoryPresets.Originals[3].Sound, bdi, meow]);
        Console.WriteLine(Locale.Get("benchmark.p99"));
        Console.WriteLine(Locale.Get("benchmark.headroom"));
        return 0;

        void Measure(string name, Settings[] voices)
        {
            using var mixer = new LiveMixer(Rate, processing: ProcessingMode.SingleThread);
            mixer.PrepareMain(voices[0], cabinet);
            for (int slot = 1; slot < voices.Length; slot++)
                mixer.Prepare(slot, voices[slot], cabinet);

            var output = new float[frames];
            int blocks = demo.Length / frames;
            var timings = new long[Math.Max(128, blocks)];
            // Exercise each model, switch, and convolution buffer before timing.
            int warmup = Math.Max(32, Rate / frames);
            int switchEvery = Math.Max(1, Rate / 8 / frames);
            long sum = 0;
            int late = 0;
            double period = (double)Stopwatch.Frequency * frames / Rate;
            for (int i = -warmup; i < timings.Length; i++)
            {
                int index = i < 0 ? i + warmup : i;
                int slot = index / switchEvery % voices.Length;
                var controls = new Controls(voices[slot], default, 440, false, slot);
                var input = demo.AsSpan(index % blocks * frames, frames);
                long start = Stopwatch.GetTimestamp();
                mixer.Render(input, output, controls);
                long elapsed = Stopwatch.GetTimestamp() - start;
                if (i < 0) continue;
                timings[i] = elapsed;
                sum += elapsed;
                if (elapsed > period) late++;
            }

            Array.Sort(timings);
            long p99 = timings[(int)Math.Ceiling(.99 * timings.Length) - 1];
            Console.WriteLine(Locale.Format("benchmark.result", name, 100 * sum / (period * timings.Length), 100 * p99 / period, late, timings.Length));
        }
    }
}
