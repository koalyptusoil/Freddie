namespace Freddie.Dsp;

// Final sample-peak limiter. No lookahead or block delay. The short peak
// hold spans a half-cycle at 20 Hz so gain doesn't follow each bass cycle.
internal sealed class OutputLimiter(int rate)
{
    readonly int holdSamples = rate / 40;
    readonly int lampSamples = rate * 4 / 10;
    readonly double release = Level.Step(80, rate);
    int hold, lamp;
    double gain = 1;

    public bool Light => lamp > 0 || gain < .99;

    public double Tick(double x)
    {
        if (!double.IsFinite(x)) return 0;
        if (lamp > 0) lamp--;
        if (hold > 0) hold--;
        else if (gain < 1)
        {
            gain += (1 - gain) * release;
            if (1 - gain < 1e-8) gain = 1;
        }

        double peak = Math.Abs(x);
        if (peak > 1)
        {
            lamp = lampSamples;
            double required = 1 / peak;
            if (required <= gain)
            {
                gain = required;
                hold = holdSamples;
            }
        }
        // Protect the ceiling from roundoff in the reciprocal.
        return Math.Clamp(gain * x, -1, 1);
    }
}
