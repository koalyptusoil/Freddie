namespace Freddie.Dsp;

// A gently biased line transformer on the amp's direct output. This is a
// voicing model, independent of the pedal circuits and the speaker feed.
internal sealed class TransformerDi(int rate)
{
    OnePole core = new(rate, 1 / (Math.Tau * 160));
    OnePole winding = new(rate, 1 / (Math.Tau * 5600));
    OnePole dc = new(rate, 1 / (Math.Tau * 4));

    public double Tick(double x)
    {
        // A leaky integral concentrates the nonlinearity in the bass. The
        // quadratic term adds H2, with a much smaller symmetric soft knee.
        double flux = core.Low(x);
        double square = flux * flux;
        double color = (.006 - .002 * flux) * (square / (1 + square));
        double y = Level.Blend(x, winding.Low(x), .30) + color;
        // Block the offset produced by the asymmetry along with input DC.
        return y - dc.Low(y);
    }

    public void Flush()
    {
        core.Flush();
        winding.Flush();
        dc.Flush();
    }
}
