using System.Runtime.Intrinsics;

namespace Freddie.Dsp;

public static class Oversampling
{
    public static bool Valid(int factor) => factor is 0 or 1 or 2 or 4 or 8;

    // Auto targets approximately 176/192 kHz at standard device rates.
    public static int Resolve(int rate, int factor) => factor switch
    {
        0 => rate <= 48000 ? 4 : rate <= 96000 ? 2 : 1,
        1 or 2 or 4 or 8 => factor,
        _ => throw new ArgumentOutOfRangeException(nameof(factor))
    };
}

// Each half-band filter splits into two all-pass branches. Process one
// base-rate frame at a time, with independent input and output histories.
internal sealed class RateConverter
{
    // Elliptic half-band pole magnitudes squared, in alternating branches.
    // First stage: order 19, pass edge .455 of its high-rate Nyquist.
    // Later stages have room for a wider transition (order 9, edge .285).
    // One lane per phase. Each pair has independent state so this needs
    // neither a horizontal reduction nor AVX2. The ninth pole is even only.
    struct HalfBand(bool outer)
    {
        Vector128<double> first, second, third, fourth;
        double last;

        static Vector128<double> Flush(Vector128<double> v) =>
            Vector128.ConditionalSelect(Vector128.LessThan(Vector128.Abs(v), Vector128.Create(Level.Floor)),
                Vector128<double>.Zero, v);

        public void Flush()
        {
            first = Flush(first);
            second = Flush(second);
            if (!outer) return;
            third = Flush(third);
            fourth = Flush(fourth);
            Level.Flush(ref last);
        }

        static Vector128<double> AllPass(Vector128<double> x, Vector128<double> coefficient, ref Vector128<double> state)
        {
            var y = state + coefficient * x;
            state = x - coefficient * y;
            return y;
        }

        public Vector128<double> Pair(Vector128<double> x)
        {
            if (!outer)
            {
                x = AllPass(x, Vector128.Create(.0470977934605243, .1857611738577568), ref first);
                return AllPass(x, Vector128.Create(.4154853141777841, .7600117538958284), ref second);
            }
            x = AllPass(x, Vector128.Create(.030617889904993614, .11560115175161832), ref first);
            x = AllPass(x, Vector128.Create(.237558912148927, .3758995751150847), ref second);
            x = AllPass(x, Vector128.Create(.5136065335436758, .6405744008722541), ref third);
            x = AllPass(x, Vector128.Create(.7536542420644171, .8551228444331376), ref fourth);
            const double a = .9511715390275302;
            double y = last + a * x[0];
            last = x[0] - a * y;
            return x.WithElement(0, y);
        }
    }

    readonly HalfBand[] up, down;
    readonly double[] samples;

    public RateConverter(int factor)
    {
        samples = new double[factor];
        int count = System.Numerics.BitOperations.Log2((uint)factor);
        up = new HalfBand[count];
        down = new HalfBand[count];
        Clear();
    }

    public void Clear()
    {
        for (int i = 0; i < up.Length; i++)
            up[i] = down[i] = new HalfBand(outer: i == 0);
    }

    public void Flush()
    {
        for (int i = 0; i < up.Length; i++)
        {
            up[i].Flush();
            down[i].Flush();
        }
    }

    public Span<double> Expand(double sample) => Expand(sample, samples);

    public Span<double> Expand(double sample, Span<double> samples)
    {
        samples[0] = sample;
        int stride = samples.Length;
        foreach (ref var stage in up.AsSpan())
        {
            for (int j = 0; j < samples.Length; j += stride)
            {
                var pair = stage.Pair(Vector128.Create(samples[j]));
                samples[j] = pair[0];
                samples[j + stride / 2] = pair[1];
            }
            stride /= 2;
        }
        return samples;
    }

    public double Reduce() => Reduce(samples);

    public double Reduce(Span<double> samples)
    {
        int stride = 1;
        for (int i = down.Length - 1; i >= 0; i--)
        {
            for (int j = 0; j < samples.Length; j += 2 * stride)
            {
                // Retain the odd output phase so both inputs are current.
                var pair = down[i].Pair(Vector128.Create(samples[j + stride], samples[j]));
                samples[j] = .5 * (pair[0] + pair[1]);
            }
            stride *= 2;
        }
        return samples[0];
    }
}
