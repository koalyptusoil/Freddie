using Freddie.Dsp;

static class PedalTests
{
    public static void Run(Action<bool, string> check)
    {
        const int rate = 48000;
        var dry = new Settings(Gate: false, Comp: false, Amp: false, Drive: false, Bdi: false);
        var on = dry with { Gate = true, Comp = true, Drive = true, Bdi = true };
        var source = Enumerable.Range(0, 32).Select(i => .42 * Math.Cos(i * .2)).ToArray();
        var samples = new double[source.Length];
        var compressor = new Compressor(rate);
        IPedal[] effects = [new NoiseGate(rate), new DiSlot(rate, 4, new(), source.Length), compressor, new Overdrive(rate)];
        foreach (var effect in effects)
        {
            void Apply(Settings settings, int ramp)
            {
                effect.Configure(settings, ramp);
                if (effect is IPreampPedal inner) inner.UpdateBypass(ramp);
                source.CopyTo(samples, 0);
                effect.Process(samples);
                effect.Flush();
            }

            Apply(dry, 0);
            bool startsDry = samples.SequenceEqual(source);
            Apply(on, 9);
            bool active = !samples.SequenceEqual(source) && samples.All(double.IsFinite);
            Apply(dry, 13);
            check(startsDry && active && samples.AsSpan(13).SequenceEqual(source.AsSpan(13)),
                $"{effect.GetType().Name} works alone and settles to dry mid-tile");
        }

        compressor.Configure(on, 0);
        for (int i = 0; i < 100; i++)
        {
            source.CopyTo(samples, 0);
            compressor.Process(samples);
        }
        compressor.EndBlock(3200);
        check(compressor.ReductionPeak >= compressor.Reduction && compressor.Reduction > 0,
            "compressor owns the peak across all tiles in one host block");
        compressor.Configure(dry, 48);
        compressor.EndBlock(0);
        check(compressor.ReductionPeak == 0 && compressor.Reduction == 0, "bypass clears the block meter even on a zero-frame update");
    }
}
