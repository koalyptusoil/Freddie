using static Freddie.Dsp.Level;

namespace Freddie.Dsp;

internal sealed class NoiseGate(int rate) : IPedal
{
    Ramp bypass;
    readonly double attack = Level.Step(1.2, rate);
    double threshold, release, gain;
    int hold, left;
    bool open;
    public void Flush() => Level.Flush(ref gain);

    public void Configure(in Settings s, int rampSamples)
    {
        bypass.Set(s.Gate ? 1 : 0, rampSamples);
        threshold = Level.Linear(s.Threshold);
        hold = (int)(s.Hold * rate / 1000);
        release = Level.Step(s.Release, rate);
    }

    public void Process(Span<double> samples)
    {
        foreach (ref double x in samples) x = Blend(x, Tick(x), bypass.Tick());
    }

    double Tick(double x)
    {
        // A 6 dB hysteresis band plus hold keeps low notes open through zero crossings.
        if (Math.Abs(x) >= threshold * (open ? .5 : 1))
        {
            open = true;
            left = hold;
        }
        else if (left > 0) left--;
        else open = false;

        gain += open ? (1 - gain) * attack : -gain * release;
        return x * gain;
    }
}
