using Freddie.Dsp;
using System.Diagnostics;

static class OversamplingBenchmark
{
    const int Rate = 48000, N = 4800;
    static readonly Settings dry = new(Gate: false, Comp: false, Amp: false, Cab: false, Output: -24);
    static readonly Settings amp = dry with { Amp = true, Gain = 18, Master = -12, Bright = true };
    static readonly Settings drive = dry with { Drive = true, Blend = 1, Dirt = 30, Tone = 7200 };
    static readonly Settings pedal = dry with { Bdi = true, BdiBlend = 1, BdiDrive = .96, BdiPresence = .9 };
    static readonly Settings meow = dry with { Bdi = true, Di = DiModel.MeowglassBsebby, Bsebby = new(Drive: .96, Blend: 1) };
    static readonly Settings stack = new(Drive: true, Bdi: true, BdiDrive: .91, Gain: 12, Cab: false, Output: -24);

    static float[] Sine(int hz, int length) => Enumerable.Range(0, length)
        .Select(i => (float)(.45 * Math.Sin(2 * Math.PI * i * hz / Rate))).ToArray();

    // Coherent 100 ms capture. Remove DC and every in-band integer harmonic
    // by orthogonal projection. Report the RMS remainder relative to the tone.
    static double Residual(int factor, Settings sound, int hz)
    {
        var chain = new SignalChain(Rate, factor);
        var samples = Sine(hz, N * 5);
        chain.Process(samples, samples, sound);
        if (chain.LimiterLight) throw new Exception("Unexpected limiting in alias test.");
        double total = 0, dc = 0, fundamental = 0;
        var tail = samples.AsSpan(4 * N);
        foreach (double x in tail) { total += x * x; dc += x; }
        double error = total / N - Math.Pow(dc / N, 2);
        for (int f = hz; f < Rate / 2; f += hz)
        {
            double real = 0, imag = 0;
            for (int i = 0; i < N; i++)
            {
                var (sin, cos) = Math.SinCos(i * (2 * Math.PI * f / Rate));
                real += tail[i] * cos;
                imag += tail[i] * sin;
            }
            double power = 2 * (real * real + imag * imag) / (N * N);
            if (f == hz) fundamental = power;
            error -= power;
        }
        if (!(fundamental > 1e-14)) throw new Exception("Missing fundamental in alias test.");
        return 10 * Math.Log10(Math.Max(1e-15, error / fundamental));
    }

    static double Cost(int factor, Settings settings)
    {
        var chain = new SignalChain(Rate, factor);
        var source = Sine(375, 128);
        var output = new float[128];
        double best = double.PositiveInfinity;
        for (int trial = 0; trial < 4; trial++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int n = 0; n < Rate / 128; n++) chain.Process(source, output, settings);
            if (trial > 0) best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        return best;
    }

    public static void Compare()
    {
        Console.WriteLine("Factor / stage / residual dBc (890, 1730, 3130, 6170 Hz) / best ms per second");
        foreach (int factor in new[] { 1, 2, 4, 8 })
        foreach (var (stage, sound) in new[] { ("Amp", amp), ("Drive", drive), ("BDI", pedal), ("Meow", meow), ("Stack", stack) })
        {
            Console.Write($"{factor}x {stage,-5} ");
            foreach (int hz in new[] { 890, 1730, 3130, 6170 })
                Console.Write($"{Residual(factor, sound, hz),7:F1}");
            Console.WriteLine($"   {Cost(factor, sound):F1} ms");
        }
    }

    public static void CheckAliases(Action<bool, string> check)
    {
        foreach (var (stage, sound) in new[] { ("Amp", amp), ("Drive", drive), ("BDI", pedal), ("Meowglass", meow) })
            check(Residual(4, sound, 3130) < Residual(1, sound, 3130) - 12, $"{stage} 4x reduces nonharmonic energy at 3130 Hz");
    }
}
