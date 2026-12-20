using static Freddie.Dsp.Level;

namespace Freddie.Dsp;

internal sealed class DiSlot : IPedal
{
    readonly Bdi21 bdi;
    readonly Meowglass bsebby;
    readonly RateConverter pedalRate;
    readonly int factor;
    readonly double[] hot, dry;
    Ramp pedalMix, modelMix;
    bool pedalActive, bdiActive, bsebbyActive;

    public DiSlot(int rate, int factor, AnalogProfile analog, int tileSize)
    {
        this.factor = factor;
        pedalRate = new(factor);
        hot = new double[tileSize * factor];
        dry = new double[hot.Length];
        bdi = new(rate * factor, analog);
        bsebby = new(rate * factor, analog);

        // Exercise the optional pedal path before the callback starts,
        // even when the first patch has its footswitch off.
        bdi.Configure(new Settings(), 0);
        bdi.Tick(0);
        bdi.Clear();
        bsebby.Configure(new BsebbySettings(), 0);
        bsebby.Tick(0);
        bsebby.Clear();
        pedalRate.Clear();
    }

    public void Configure(in Settings s, int n)
    {
        int inner = n * factor;
        bool meow = s.Di == DiModel.MeowglassBsebby;
        if (bdiActive || !meow) bdi.Configure(s, bdiActive ? inner : 0);
        if (bsebbyActive || meow) bsebby.Configure(s.Bsebby, bsebbyActive ? inner : 0);
        pedalMix.Set(s.Bdi ? 1 : 0, n);
        if (s.Bdi || !pedalActive) modelMix.Set(meow ? 1 : 0, pedalActive ? n : 0);
    }

    public void Flush()
    {
        if (pedalActive) pedalRate.Flush();
        if (bdiActive) bdi.Flush();
        if (bsebbyActive) bsebby.Flush();
    }

    public void Process(Span<double> input)
    {
        if (!pedalActive && pedalMix.IsAt(0)) return;
        // A model or bypass fade can finish anywhere inside a block. Run
        // transitions sample by sample to preserve the exact cleanup point.
        bool steady = bdiActive != bsebbyActive && modelMix.IsAt(bdiActive ? 0 : 1);
        if (!steady || !pedalMix.IsAt(1))
        {
            foreach (ref double x in input) x = Transition(x);
            return;
        }

        var samples = hot.AsSpan(0, input.Length * factor);
        for (int i = 0; i < input.Length; i++)
            pedalRate.Expand(input[i] * SignalChain.VoltsPerFullScale, samples.Slice(i * factor, factor));
        if (bdiActive) bdi.Process(samples, dry);
        else bsebby.Process(samples, dry);
        for (int i = 0; i < input.Length; i++)
        {
            double wet = pedalRate.Reduce(samples.Slice(i * factor, factor));
            input[i] = Blend(input[i], wet / SignalChain.VoltsPerFullScale, 1);
        }
    }

    double Transition(double x)
    {
        double mix = pedalMix.Tick();
        double model = modelMix.Tick();
        if (bdiActive && (mix == 0 || model == 1)) { bdi.Clear(); bdiActive = false; }
        if (bsebbyActive && (mix == 0 || model == 0)) { bsebby.Clear(); bsebbyActive = false; }
        if (mix == 0)
        {
            // No idle circuit cost across the four extra live voices. Drop
            // stale capacitor/filter history once the bypass fade completes.
            if (pedalActive)
            {
                pedalRate.Clear();
                pedalActive = false;
            }
            return x;
        }
        pedalActive = true;
        var samples = pedalRate.Expand(x * SignalChain.VoltsPerFullScale);
        // Both models use the same oversampling filters. Run them together
        // only for the short transition, in parallel from the same input.
        bdiActive = model < 1;
        bsebbyActive = model > 0;
        if (!bsebbyActive)
            foreach (ref double v in samples) v = bdi.Tick(v);
        else if (!bdiActive)
            foreach (ref double v in samples) v = bsebby.Tick(v);
        else
            foreach (ref double v in samples) v = Blend(bdi.Tick(v), bsebby.Tick(v), model);
        return Blend(x, pedalRate.Reduce() / SignalChain.VoltsPerFullScale, mix);
    }
}
