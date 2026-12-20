using static Freddie.Dsp.Level;

namespace Freddie.Dsp;

internal sealed class Compressor(int rate) : IPedal
{
    double envelope, attack, release, center, slope;
    Ramp makeup, bypass;
    bool enabled;
    int peakHold;
    float reduction, reductionPeak, maxReduction;
    double current;
    public float Reduction => Volatile.Read(ref reduction);
    public float ReductionPeak => Volatile.Read(ref reductionPeak);

    public void Flush() => Level.Flush(ref envelope);

    public void Configure(in Settings s, int ramp)
    {
        enabled = s.Comp;
        bypass.Set(enabled ? 1 : 0, ramp);
        center = s.KneeCenter;
        slope = 1 - 1 / s.Ratio;
        attack = Level.Step(s.Attack, rate);
        release = Level.Step(s.Recovery, rate);
        makeup.Set(Level.Linear(s.Makeup), ramp);
    }

    public void Process(Span<double> samples)
    {
        float peak = maxReduction;
        foreach (ref double x in samples)
        {
            x = Blend(x, Tick(x), bypass.Tick());
            peak = Math.Max(peak, (float)current);
        }
        maxReduction = peak;
    }

    double Tick(double x)
    {
        double level = Math.Abs(x);
        envelope += (level - envelope) * (level > envelope ? attack : release);
        double over = 20 * Math.Log10(envelope + 1e-12) - center;
        // Quadratic 6 dB soft knee joins the two slopes continuously.
        current = slope * (over <= -3 ? 0 : over >= 3 ? over : (over + 3) * (over + 3) / 12);
        return x * Level.Linear(-current) * makeup.Tick();
    }

    public void EndBlock(int frames)
    {
        // Capture short transients between UI polls. Hold the peak for
        // 350 ms and fall by 24 dB per second, independent of buffer size.
        float marker = reductionPeak;
        if (!enabled) { marker = 0; peakHold = 0; }
        else if (maxReduction >= marker) { marker = maxReduction; peakHold = rate * 35 / 100; }
        else
        {
            peakHold -= frames;
            if (peakHold < 0)
            {
                marker = Math.Max(maxReduction, marker + 24f * peakHold / rate);
                peakHold = 0;
            }
        }
        Volatile.Write(ref reductionPeak, marker);
        Volatile.Write(ref reduction, enabled ? (float)current : 0);
        maxReduction = 0;
    }
}
