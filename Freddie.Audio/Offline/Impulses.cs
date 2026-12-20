using Freddie.Localization;

namespace Freddie.Audio;

public static class Impulses
{
    public static float[] Load(string path, int rate)
    {
        using var wav = new WaveInput(path);
        if (wav.Frames > wav.Rate) throw new InvalidDataException(Locale.Get("wave.tooLong"));
        var samples = new float[wav.Frames];
        wav.Read(samples);
        if (samples.Any(x => !float.IsFinite(x)) || samples.All(x => x == 0))
            throw new InvalidDataException(Locale.Get("wave.invalidImpulse"));
        if (rate == wav.Rate) return samples;

        // Windowed sinc interpolation. Preserve the FIR's DC gain across sample rates.
        double step = (double)wav.Rate / rate, cutoff = Math.Min(1, 1 / step);
        int radius = (int)Math.Ceiling(20 / cutoff);
        var result = new float[Math.Max(1, (int)Math.Round(samples.Length / step))];
        for (int i = 0; i < result.Length; i++)
        {
            double t = i * step, sum = 0;
            for (int k = Math.Max(0, (int)t - radius + 1); k <= Math.Min(samples.Length - 1, (int)t + radius); k++)
            {
                double x = (t - k) * Math.PI * cutoff;
                double sinc = Math.Abs(x) < 1e-8 ? 1 : Math.Sin(x) / x;
                sum += samples[k] * sinc * (.5 + .5 * Math.Cos(Math.PI * (t - k) / radius));
            }
            result[i] = (float)(sum * cutoff * step);
        }
        return result;
    }

    // Synthetic bass cabinet for immediate audition. No captured speaker data.
    public static float[] Studio(int rate)
    {
        var ir = new float[rate / 16];
        ir[0] = 1;
        Filter(ir, rate, 48, .93, high: true);
        Filter(ir, rate, Math.Min(4500, rate * .4), .83);
        Filter(ir, rate, Math.Min(6100, rate * .44), .61);
        int delay = (int)(rate * .00042);
        for (int i = ir.Length - 1; i >= delay; i--)
            ir[i] = .88f * ir[i] + .12f * ir[i - delay];
        return ir;
    }

    static void Filter(float[] ir, int rate, double hz, double q, bool high = false)
    {
        double w = 2 * Math.PI * hz / rate, cos = Math.Cos(w), a = Math.Sin(w) / (2 * q);
        double b = (1 + (high ? cos : -cos)) / (2 * (1 + a)), z1 = 0, z2 = 0;
        for (int i = 0; i < ir.Length; i++)
        {
            double x = ir[i], y = b * x + z1;
            z1 = z2 + (high ? -2 : 2) * b * x + 2 * cos * y / (1 + a);
            z2 = b * x - (1 - a) * y / (1 + a);
            ir[i] = (float)y;
        }
    }
}
