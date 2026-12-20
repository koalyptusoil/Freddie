using System.Numerics;

namespace Freddie.Dsp;

// In-place radix-2 FFT. Inverse results are unscaled.
internal sealed class FourierPlan
{
    readonly int N;
    readonly Complex[] roots;
    readonly int[] reverse;

    public FourierPlan(int size)
    {
        if (!BitOperations.IsPow2(size) || size < 2) throw new ArgumentOutOfRangeException(nameof(size));
        N = size;
        int half = size / 2;
        roots = new Complex[half];
        reverse = new int[N];
        for (int i = 0; i < half; i++)
            roots[i] = Complex.FromPolarCoordinates(1, -Math.PI * i / half);
        for (int i = 1; i < N; i++)
            reverse[i] = (reverse[i >> 1] >> 1) | ((i & 1) * half);
    }

    public void Transform(Complex[] x, bool inverse = false)
    {
        for (int i = 0; i < N; i++)
            if (i < reverse[i]) (x[i], x[reverse[i]]) = (x[reverse[i]], x[i]);
        for (int half = 1; half < N; half *= 2)
        {
            int stride = N / (2 * half);
            for (int j = 0; j < half; j++)
            {
                var w = roots[j * stride];
                if (inverse) w = Complex.Conjugate(w);
                for (int i = j; i < N; i += 2 * half)
                {
                    var a = x[i];
                    var b = x[i + half] * w;
                    x[i] = a + b;
                    x[i + half] = a - b;
                }
            }
        }
    }
}
