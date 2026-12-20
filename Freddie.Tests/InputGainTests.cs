using Freddie.Dsp;

static class InputGainTests
{
    const int Rate = 48000, Hz = 200;

    static float[] Tone(double peak) => Enumerable.Range(0, Rate / 4)
        .Select(i => (float)(peak * Math.Sin(2 * Math.PI * Hz * i / Rate))).ToArray();

    static float[] Render(Settings sound, float[] signal, int block = 127)
    {
        var chain = new SignalChain(Rate);
        float[] output = new float[signal.Length];
        for (int i = 0; i < signal.Length; i += block)
            chain.Process(signal.AsSpan(i, Math.Min(block, signal.Length - i)), output.AsSpan(i), sound);
        if (chain.LimiterLight) throw new Exception("Limiter engaged during analog gain test.");
        return output;
    }

    // Compare harmonic ratios after settling, over an integer number of cycles.
    static double Third(float[] samples)
    {
        double Magnitude(int harmonic)
        {
            double real = 0, imag = 0;
            for (int i = samples.Length / 2; i < samples.Length; i++)
            {
                double phase = i * (2 * Math.PI * Hz * harmonic / Rate);
                real += samples[i] * Math.Cos(phase);
                imag += samples[i] * Math.Sin(phase);
            }
            return Math.Sqrt(real * real + imag * imag);
        }
        return Magnitude(3) / Magnitude(1);
    }

    public static void Run(Action<bool, string> check)
    {
        Settings dry = new(Gate: false, Comp: false, Amp: false, Cab: false, Output: -24);
        Settings amp = dry with { Amp = true, Gain = 9, Master = -24 };
        Settings pedal = dry with { Bdi = true, BdiDrive = .94, BdiBlend = 1, BdiLevel = .2 };
        Settings meow = dry with { Bdi = true, Di = DiModel.MeowglassBsebby, Bsebby = new(Drive: .35, Blend: 1) };
        Settings drive = dry with { Drive = true, Dirt = 8, Blend = 1 };
        Settings stack = amp with { Bdi = true, BdiDrive = .85, Drive = true, Bright = true, Bass = .6 };
        var source = Tone(.12);
        var louder = Tone(.96);
        double boost = 20 * Math.Log10(8);
        foreach (var (name, sound) in new[] { ("bypass", dry), ("preamp", amp), ("BDI", pedal),
                     ("Meowglass", meow), ("rack overdrive", drive), ("stacked circuit", stack) })
        {
            var hot = Render(sound with { Input = boost }, source);
            check(hot.SequenceEqual(Render(sound, louder, 512)), $"{name} responds identically to input gain and a hotter source");
            var quieter = Render(sound with { Input = boost, Output = sound.Output - boost }, source);
            check(hot.Zip(quieter, (a, b) => a == 8 * b).All(equal => equal),
                $"{name} preserves the driven waveform when output is reduced");
        }
        foreach (var (name, sound, level) in new[] { ("discrete gain", amp, .08),
                     ("BDI wet", pedal, .06), ("rack drive", drive, .025),
                     ("Meowglass wet", meow, .004),
                     ("Meowglass input buffer", meow with { Bsebby = new(Blend: 0) }, .55),
                     ("BDI input buffer", pedal with { BdiBlend = 0, BdiLevel = .05, BdiDrive = 0 }, .55),
                     ("amp mixer", amp with { Gain = 3, Master = 3 }, .04) })
        {
            float[] tone = Tone(level);
            double clean = Third(Render(sound, tone));
            double driven = Third(Render(sound with { Input = 24 }, tone));
            Console.WriteLine($"{name} H3/fundamental at 0 and +24 dB input: {clean:P4}, {driven:P4}");
            check(driven > .01 && driven > 2 * clean, $"{name} develops harmonics with fixed stage controls");
        }

        var bypassed = Render(dry with { Input = 24 }, louder);
        check(Third(bypassed) < 1e-6 && bypassed.Zip(louder, (a, b) => a == b).All(equal => equal),
            "input above digital full scale passes uncolored through bypass to compensating output trim");
        var lowMaster = Render(amp with { Input = 18 }, source);
        var highMaster = Render(amp with { Input = 18, Master = -18 }, source);
        check(Third(lowMaster) > .01 && Math.Abs(Third(lowMaster) - Third(highMaster)) < 1e-6,
            "lower amp volume retains saturation before the volume pot");
        var hotStack = stack with { Input = 24, Treble = 1, Deep = true };
        check(Render(hotStack, source, 1).SequenceEqual(Render(hotStack, source, 4096)),
            "overdriven oversampled pedal and amp are independent of callback size");
    }
}
