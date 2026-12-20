using Freddie.Dsp;
using System.Numerics;

static class OversamplingTests
{
    public static void Run(Action<bool, string> check)
    {
        foreach (int hz in new[] { 44100, 48000, 88200, 96000, 176400, 192000 })
        {
            var chain = new SignalChain(hz);
            check(chain.Rate * chain.Factor is 176400 or 192000, $"Auto oversampling at {hz} Hz");
        }
        bool rejected = false;
        try { _ = new SignalChain(48000, 3); }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        check(rejected, "invalid factor rejected at setup");
        foreach (int factor in new[] { 1, 2, 4, 8 })
        {
            if (factor > 1) Filter(factor, check);
            var dry = new Settings(Gate: false, Comp: false, Cab: false, Amp: false, Output: 0);
            var hot = dry with { Bdi = true, Drive = true, Amp = true, Input = 18, Gain = 20, Output = 12 };
            var x = Enumerable.Range(0, 4096).Select(i => (float)(.4 * Math.Sin(i * .11))).ToArray();
            var y = new float[x.Length];
            var chain = new SignalChain(48000, factor);
            chain.Process(x, y, dry);
            check(y.SequenceEqual(x), $"{factor}x dry path is bit transparent");
            // Keep the limiter idle so its 80 ms recovery cannot mask the bypass ramp.
            chain.Process(x, y, hot with { Input = 0, Output = -24 });
            var other = new SignalChain(48000, factor);
            var z = (float[])x.Clone();
            other.Process(x, y, hot);
            var split = new SignalChain(48000, factor);
            for (int i = 0; i < z.Length; i += 37)
            {
                var block = z.AsSpan(i, Math.Min(37, z.Length - i));
                split.Process(block, block, hot);
            }
            check(z.SequenceEqual(y) && z.All(v => float.IsFinite(v) && Math.Abs(v) <= 1),
                $"{factor}x in-place streaming is block-independent and bounded");
            chain.Process(x, y, dry);
            check(y.AsSpan(480).SequenceEqual(x.AsSpan(480)), $"{factor}x bypass settles within 10 ms");
            var silence = new float[4096];
            chain.Process(silence, y, dry with { Bdi = true });
            check(y.All(v => v == 0), $"{factor}x re-enabling pedal cannot replay old filter state");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                chain.Process(x.AsSpan(0, 512), y, i % 2 == 0 ? dry : hot);
            check(GC.GetAllocatedBytesForCurrentThread() == before, $"{factor}x switching effects allocates zero bytes");
            var extreme = new SignalChain(192000, factor);
            extreme.Process(x, y, hot with { BdiBass = 1, BdiTreble = 1, BdiDrive = 1, Treble = 1 });
            check(y.All(float.IsFinite) && y.Any(v => Math.Abs(v) > .001), $"{factor}x high-rate circuits are stable");
        }
        OversamplingBenchmark.CheckAliases(check);
    }

    static void Filter(int factor, Action<bool, string> check)
    {
        // Measure each direction separately. A round trip alone could
        // conceal poor image suppression in a complementary filter pair.
        const int n = 4096;
        var converter = new RateConverter(factor);
        var response = new Complex[n * factor];
        var bin = new Complex[n];
        double area = 0, moment = 0;
        for (int i = 0; i < n; i++)
        {
            var expanded = converter.Expand(i == 0 ? 1 : 0);
            for (int j = 0; j < factor; j++) response[i * factor + j] = expanded[j] / factor;
            double value = converter.Reduce();
            area += value;
            moment += i * value;
            bin[i] = value;
        }
        new FourierPlan(response.Length).Transform(response);
        new FourierPlan(n).Transform(bin);
        double pass = 0, stop = 0;
        for (int k = 0; k <= response.Length / 2; k++)
        {
            if (k <= n * .455) pass = Math.Max(pass, Math.Abs(response[k].Magnitude - 1));
            if (k >= n * .545) stop = Math.Max(stop, response[k].Magnitude);
        }
        check(pass < 1e-6 && stop < 1e-5, $"{factor}x interpolator passband flat, images below -100 dB");
        // The transition band lies above .455 of the device rate.
        double maxError = bin.Take((int)(n * .455) + 1).Max(b => Math.Abs(b.Magnitude - 1));
        check(maxError < 1e-6 && bin.All(b => b.Magnitude <= 1.00001) && Math.Abs(area - 1) < 1e-9 && moment is > 0 and < 6,
            $"{factor}x round trip passband error {maxError:E2}, low-frequency delay {moment:F3} frames");
        // Inject an image at 0.75 times the device rate into the decimator.
        converter.Clear();
        double worst = 0;
        for (int i = 0; i < n; i++)
        {
            var frame = converter.Expand(0);
            for (int j = 0; j < factor; j++) frame[j] = Math.Sin(1.5 * Math.PI * (i + (double)j / factor));
            double value = converter.Reduce();
            if (i > n / 2) worst = Math.Max(worst, Math.Abs(value));
        }
        check(worst < 1e-5, $"{factor}x decimator rejects out-of-band tone below -100 dB");
    }
}
