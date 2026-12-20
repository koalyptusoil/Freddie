using Freddie.Dsp;

static class TransformerDiTests
{
    // Measure the transformer alone so harmonics already in the amp don't
    // mask a small change. Capture one full second after a second of settling.
    static (double GainDb, double H2, double H3, double Dc) Measure(int rate, int hz, double peak)
    {
        var di = new TransformerDi(rate);
        double dc = 0;
        var signal = new double[rate];
        for (int i = 0; i < 2 * rate; i++)
        {
            double y = di.Tick(peak * Math.Sin(Math.Tau * hz * i / rate));
            if (i < rate) continue;
            signal[i - rate] = y;
            dc += y;
        }
        double Amplitude(int harmonic)
        {
            double a = 0, b = 0;
            for (int i = 0; i < rate; i++)
            {
                var (sin, cos) = Math.SinCos(Math.Tau * hz * harmonic * i / rate);
                a += signal[i] * sin;
                b += signal[i] * cos;
            }
            return 2 * Math.Sqrt(a * a + b * b) / rate;
        }
        double fundamental = Amplitude(1);
        return (20 * Math.Log10(fundamental / peak), Amplitude(2) / fundamental, Amplitude(3) / fundamental, dc / rate);
    }

    public static void Run(Action<bool, string> check)
    {
        foreach (int rate in new[] { 8000, 44100, 48000, 96000, 192000 })
        {
            var bass = Measure(rate, 80, .25);
            var hot = Measure(rate, 80, 1);
            Console.WriteLine($"Transformer DI at {rate} Hz, 80 Hz input, H2 at 0.25 / 1 peak: {bass.H2:P4} / {hot.H2:P4}");
            check(bass.H2 is > .0004 and < .0008 && bass.H3 < bass.H2 / 10 &&
                hot.H2 > bass.H2 && hot.H2 < .002 && Math.Abs(hot.Dc) < 1e-8,
                "DI adds a small level-dependent second harmonic without DC");
        }
        var low = Measure(48000, 31, .25);
        var mid = Measure(48000, 1000, .25);
        var high = Measure(48000, 8000, .25);
        Console.WriteLine($"Transformer DI gain at 31 Hz / 1 kHz / 8 kHz: {low.GainDb:F3} / {mid.GainDb:F3} / {high.GainDb:F3} dB");
        check(Math.Abs(low.GainDb) < .1 && Math.Abs(mid.GainDb) < .1 && high.GainDb is > -3 and < -1 &&
            mid.H2 < .00005, "DI keeps low B and mids intact and softens the top end");
    }
}
