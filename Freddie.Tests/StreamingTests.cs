using Freddie.Dsp;

static class StreamingTests
{
    public static void Run(Action<bool, string> check)
    {
        // Compare the fast path to the per-sample model used in crossfades.
        // Exercise partial blocks, changing pot positions and both voicing switches.
        const int rate = 192000;
        var profile = new AnalogProfile(15, 8.4, 8.2, 33);
        var amp = new CleanPreamp(rate, profile);
        var referenceAmp = new CleanPreamp(rate, profile);
        var bdi = new Bdi21(rate, profile);
        var referenceBdi = new Bdi21(rate, profile);
        var cat = new Meowglass(rate, profile);
        var referenceCat = new Meowglass(rate, profile);
        var input = new double[257];
        var block = new double[input.Length];
        var scratch = new double[input.Length];
        var random = new Random(146);
        for (int i = 0; i < 48; i++)
        {
            int count = 1 + i * 73 % input.Length;
            var samples = block.AsSpan(0, count);
            for (int j = 0; j < count; j++) input[j] = random.NextDouble() * 2 - 1;
            int ramp = i % 5 == 0 ? 0 : i * 13;
            var sound = new Settings(Bass: Math.Sin(i), LoMid: Math.Cos(i), Bright: i % 3 == 0,
                BdiBass: i % 2, BdiTreble: i % 4 / 3.0, BdiBlend: i % 3 / 2.0);
            var pedal = new BsebbySettings(Drive: i % 3 / 2.0, Attack: (Voicing)(i % 3), Grunt: (Voicing)(i / 3 % 3));
            amp.Configure(sound, ramp);
            referenceAmp.Configure(sound, ramp);
            input.AsSpan(0, count).CopyTo(samples);
            amp.Process(samples);
            Compare(samples, referenceAmp.Tick);

            bdi.Configure(sound, ramp);
            referenceBdi.Configure(sound, ramp);
            input.AsSpan(0, count).CopyTo(samples);
            bdi.Process(samples, scratch);
            Compare(samples, referenceBdi.Tick);

            cat.Configure(pedal, ramp);
            referenceCat.Configure(pedal, ramp);
            input.AsSpan(0, count).CopyTo(samples);
            cat.Process(samples, scratch);
            Compare(samples, referenceCat.Tick);
        }
        check(true, "batched amp and DI circuits match the scalar models through ramps and voicing changes");

        void Compare(Span<double> samples, Func<double, double> tick)
        {
            for (int j = 0; j < samples.Length; j++)
                if (samples[j] != tick(input[j])) throw new Exception($"Sample mismatch in {tick.Target} at {j}");
        }

        // The oversampler must settle to exact silence instead of circulating
        // subnormal values after playing. No zeroing of a normal bass attack.
        var converter = new RateConverter(4);
        converter.Expand(1);
        converter.Reduce();
        double tail = 0;
        for (int i = 0; i < 48000; i++)
        {
            converter.Expand(0);
            tail = converter.Reduce();
            if (i % 128 == 127) converter.Flush();
        }
        check(tail == 0 && converter.Expand(1)[0] != 0, "oversampling histories settle to zero and the next note starts immediately");
    }
}
