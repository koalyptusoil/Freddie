using static Freddie.Dsp.Level;

namespace Freddie.Dsp;

internal sealed class Overdrive(int rate) : IPreampPedal
{
    bool enabled;
    Ramp bypass;
    public bool Audible { get; private set; }
    public void UpdateBypass(int rampSamples) => bypass.Set(enabled ? 1 : 0, rampSamples);

    readonly double crossover = 1 - Math.Exp(-2 * Math.PI * 140 / rate);
    double low, last, filtered, previousRoot = 1;
    Ramp amount, mix, tone, trim;

    public void Flush()
    {
        Level.Flush(ref low);
        Level.Flush(ref last);
        Level.Flush(ref filtered);
    }

    public void Configure(in Settings s, int ramp)
    {
        enabled = s.Drive;
        Audible = enabled && s.Blend > 0;
        amount.Set(Level.Linear(s.Dirt) * 3, ramp);
        trim.Set(.32 * Level.Linear(-s.Dirt * .11), ramp);
        mix.Set(s.Blend, ramp);
        tone.Set(1 - Math.Exp(-2 * Math.PI * s.Tone / rate), ramp);
    }

    public void Process(Span<double> samples)
    {
        foreach (ref double x in samples) x = Blend(x, Tick(x), bypass.Tick());
    }

    double Tick(double x)
    {
        low += crossover * (x - low);
        double hot = (x - .82 * low) * amount.Tick();
        // First-order antiderivative antialiasing for x/sqrt(1+x²).
        // Rationalizing the divided difference avoids a singularity at equal samples.
        double root = Math.Sqrt(1 + hot * hot);
        double shaped = (hot + last) / (root + previousRoot);
        last = hot;
        previousRoot = root;
        filtered += tone.Tick() * (shaped - filtered);
        double wet = low * .82 + filtered * trim.Tick();
        return x + mix.Tick() * (wet - x);
    }
}
