namespace Freddie.Dsp;

// Topology-preserving state variable filter. The graph and the audio path
// share the same prewarped frequency, damping and output mix.
public readonly record struct EqFilter(double G, double K, double Dry, double Band, double Low)
{
    public static EqFilter Design(EqBand band, int rate)
    {
        double g = Math.Tan(Math.PI * Math.Min(band.Hz / rate, .49));
        double k = 1 / band.Q;
        double a = Math.Pow(10, band.Gain / 40);
        return band.Shape switch
        {
            EqShape.LowCut => new(g, k, 1, -k, -1),
            EqShape.HighCut => new(g, k, 0, 0, 1),
            EqShape.Notch => new(g, k, 1, -k, 0),
            EqShape.LowShelf => new(g / Math.Sqrt(a), k, 1, k * (a - 1), a * a - 1),
            EqShape.HighShelf => new(g * Math.Sqrt(a), k, a * a, k * a * (1 - a), 1 - a * a),
            _ => new(g, k / a, 1, k / a * (a * a - 1), 0)
        };
    }

    public double ResponseDb(double hz, int rate)
    {
        double r = Math.Tan(Math.PI * hz / rate) / G;
        double x = 1 - r * r, y = K * r;
        double u = Dry * x + Low, v = Dry * y + Band * r;
        return 10 * Math.Log10(Math.Max(1e-16, (u * u + v * v) / (x * x + y * y)));
    }
}
