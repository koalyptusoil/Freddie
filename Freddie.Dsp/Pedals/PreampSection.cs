using static Freddie.Dsp.Level;

namespace Freddie.Dsp;

// The drive and amp share an oversampler. During a fade to dry, freeze
// the inner bypass targets until the entire section has faded out.
internal interface IPreampPedal : IPedal
{
    bool Audible { get; }
    void UpdateBypass(int rampSamples);
}

internal sealed class PreampSection
{
    readonly int factor;
    readonly IPreampPedal[] pedals;
    readonly RateConverter converter;
    readonly CleanPreamp amp;
    readonly double[] hot, dry;
    Ramp ampMix, sectionMix;

    public PreampSection(int rate, int factor, AnalogProfile analog, int tileSize)
    {
        this.factor = factor;
        converter = new(factor);
        hot = new double[tileSize * factor];
        dry = new double[hot.Length];
        int innerRate = rate * factor;
        var order = PedalOrder.Preamp;
        pedals = new IPreampPedal[order.Length];
        for (int i = 0; i < order.Length; i++)
            pedals[i] = order[i] switch
            {
                PedalSlot.Drive => new Overdrive(innerRate),
                _ => throw new ArgumentOutOfRangeException(nameof(order))
            };
        amp = new(innerRate, analog);
    }

    public void Configure(in Settings sound, int rampSamples)
    {
        int inner = rampSamples * factor;
        bool audible = sound.Amp;
        foreach (var pedal in pedals)
        {
            pedal.Configure(sound, inner);
            audible |= pedal.Audible;
        }
        amp.Configure(sound, inner);
        sectionMix.Set(audible ? 1 : 0, rampSamples);
        if (audible || rampSamples == 0)
        {
            foreach (var pedal in pedals) pedal.UpdateBypass(inner);
            ampMix.Set(sound.Amp ? 1 : 0, inner);
        }
    }

    public void Process(Span<double> input)
    {
        var samples = hot.AsSpan(0, input.Length * factor);
        for (int i = 0; i < input.Length; i++)
            converter.Expand(input[i], samples.Slice(i * factor, factor));
        foreach (var pedal in pedals) pedal.Process(samples);
        samples.CopyTo(dry);
        amp.Process(samples);
        for (int i = 0; i < samples.Length; i++)
            samples[i] = Blend(dry[i], samples[i], ampMix.Tick());
        for (int i = 0; i < input.Length; i++)
        {
            double wet = converter.Reduce(samples.Slice(i * factor, factor));
            input[i] = Blend(input[i], wet, sectionMix.Tick());
        }
    }

    public void Flush()
    {
        converter.Flush();
        foreach (var pedal in pedals) pedal.Flush();
        amp.Flush();
    }
}
