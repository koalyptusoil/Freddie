using Freddie.Dsp;

static class AnalogTests
{
    const int Rate = 192000;
    static readonly Settings noon = new(Gain: 9, Master: -3);

    // Measure RMS after settling. Each window contains an integer number of cycles.
    static double[] Response(double hz, double rms, AnalogProfile profile)
    {
        var amp = new CleanPreamp(Rate, profile);
        amp.Configure(noon, 0);
        var tl = Device.Tl07(4.5);
        var presence = new FeedbackAmp(Rate, tl, 330e3, 220e-12, 10e-9);
        var drive = new FeedbackAmp(Rate, tl, 330e3, 220e-12);
        var meow = new FeedbackAmp(Rate, tl, 330e3, 47e-12);
        var pair = new Meowglass.FetPair(Rate, 4.39, default);
        pair.Configure(Voicing.Flat, 0);
        var power = new double[11];
        for (int i = 0; i < Rate / 4; i++)
        {
            double x = Math.Sqrt(2) * rms * Math.Sin(i * hz * 2 * Math.PI / Rate);
            amp.Tick(x);
            double p = presence.Tick(x, 18300), d = drive.Tick(x, 18300), m = meow.Tick(x, 13300), a = pair.Tick(x);
            if (i < Rate / 5) continue;
            Add(0, amp.Tp1002); Add(1, amp.Tp1003); Add(2, amp.Tp1005); Add(3, amp.Tp1006);
            Add(4, p); Add(5, d); Add(6, m); Add(7, a);
            Add(8, amp.Tp1007); Add(9, amp.Tp1008); Add(10, amp.Tp1012);
        }
        void Add(int index, double x) => power[index] += x * x;
        return power.Select(p => Math.Sqrt(p / (Rate / 20))).ToArray();
    }

    // Same 250 mV peak, 200 Hz stimulus and final period as the
    // transient/Fourier analysis in analog.cir.
    static void Harmonics(Action<bool, string> check)
    {
        var pair = new Meowglass.FetPair(Rate, 4.39, default);
        pair.Configure(Voicing.Flat, 0);
        var amp = new CleanPreamp(Rate, new());
        amp.Configure(noon, 0);
        const int period = Rate / 200;
        var fet = new double[period];
        var bridge = new double[period];
        for (int i = 0; i < 16 * period; i++)
        {
            double x = .25 * Math.Sin(i * 2 * Math.PI / period);
            fet[i % period] = pair.Tick(x);
            amp.Tick(x);
            bridge[i % period] = amp.Tp1006;
        }
        static double Peak(double[] signal, int harmonic)
        {
            double a = 0, b = 0;
            for (int i = 0; i < period; i++)
            {
                var (s, c) = Math.SinCos(2 * Math.PI * i * harmonic / period);
                a += signal[i] * s;
                b += signal[i] * c;
            }
            return 2 * Math.Sqrt(a * a + b * b) / period;
        }
        foreach (var (signal, name, harmonic, reference) in new[] {
            (fet,"J201 pair",1,.08964673), (fet,"J201 pair",2,.00469969),
            (fet,"J201 pair",3,.0006796), (bridge,"AG bridge",1,6.98039), (bridge,"AG bridge",3,.00214178) })
        {
            double actual = Peak(signal, harmonic);
            Console.WriteLine($"{name} H{harmonic} {actual:G6} vs {reference:G6} V");
            check(Math.Abs(actual / reference - 1) < (harmonic == 1 ? .01 : .12),
                $"{name} harmonic {harmonic} tracks ngspice transient");
        }
    }

    public static void Run(Action<bool, string> check)
    {
        var measured = Response(1000, .0775, new());
        foreach (var (node, index, service) in new[] { (2, 0, .075), (3, 1, .073), (5, 2, 2.34), (6, 3, 2.2), (7, 8, .825), (8, 9, 2.87), (12, 10, .513) })
        {
            double error = 20 * Math.Log10(measured[index] / service);
            Console.WriteLine($"TP10{node:D2} measured {measured[index]:F5} V vs {service:F5} V ({error:F3} dB)");
            check(Math.Abs(error) < .2, $"AG service level TP10{node:D2}");
        }
        // Frozen ngspice 44.2 AC magnitudes from Circuits/analog.cir in
        // TP2, TP3, TP5, TP6, Presence, Drive, IC3.1, Attack order.
        double[][] reference =
        [
            [40, 0.93992221, 0.86523274, 19.837323, 18.718808, 1.3388459, 19.027623, 25.808265, 0.054408694],
            [80, 0.95027614, 0.92328967, 26.692134, 25.187115, 2.0364611, 19.017908, 25.807574, 0.13771314],
            [200, 0.95323578, 0.94131356, 29.614733, 27.944925, 4.4403893, 18.950314, 25.802734, 0.35777902],
            [1000, 0.95374067, 0.94466478, 30.174724, 28.473342, 13.356068, 17.280321, 25.665608, 0.84608305],
            [5000, 0.95277525, 0.94382135, 28.959209, 27.326363, 7.6551309, 7.6127223, 22.820221, 1.093206],
            [10000, 0.94971053, 0.94078371, 25.810991, 24.355655, 4.2018346, 4.1388829, 17.746309, 1.1030865],
        ];
        foreach (var row in reference)
        {
            const double rms = .0001;
            var values = Response(row[0], rms, new());
            var errors = row.Skip(1).Select((r, i) => 20 * Math.Log10(values[i] / (r * rms))).ToArray();
            Console.WriteLine($"{row[0]} Hz error dB: " + string.Join(" ", errors.Select(x => x.ToString("F4"))));
            check(errors.All(x => Math.Abs(x) < .25), $"eight SPICE reference gains at {row[0]} Hz");
        }
        Harmonics(check);
        // A TL07x at noise gain 100 has a nominal closed-loop pole of 30 kHz.
        var pole = new OpAmp(1536000, Device.Tl07(4.5), 100);
        double energy = 0;
        for (int i = 0; i < 3072; i++)
        {
            double v = pole.Tick(Math.Sin(i * Math.PI * 2 * 30000 / 1536000));
            if (i >= 1536) energy += v * v;
        }
        check(Math.Abs(10 * Math.Log10(energy / 768) + 3.0103) < .02, "TL07x closed-loop bandwidth follows noise gain");
        var fast = new OpAmp(1536000, Device.Tl07(16.5));
        var slow = new OpAmp(1536000, Device.Rc4558(4.5));
        double x0 = slow.Tick(-100);
        for (int i = 0; i < 10; i++) x0 = slow.Tick(-100);
        check(Math.Abs(slow.Tick(100) - x0 - 2.2 / 1.536) < 1e-9 &&
              Math.Abs(fast.Tick(100) - 13 / 1.536) < 1e-9, "RC4558 and TL07x slew limits in volts per microsecond");
        var voice = new AnalogProfile(ToleranceSeed: 33);
        var first = Response(200, .03, voice);
        check(first.SequenceEqual(Response(200, .03, voice)) && !first.SequenceEqual(Response(200, .03, voice with { ToleranceSeed = 34 })),
            "physical component realization is deterministic and seed-sensitive");
        double min = double.PositiveInfinity, max = 0;
        for (int seed = 1; seed <= 24; seed++)
        {
            var amp = new CleanPreamp(Rate, new(ToleranceSeed: seed));
            amp.Configure(noon, 0);
            double sum = 0;
            for (int j = 0; j < Rate / 10; j++)
            {
                amp.Tick(.0775 * Math.Sqrt(2) * Math.Sin(2 * Math.PI * j * 1000 / Rate));
                if (j >= Rate / 20) sum += amp.Tp1012 * amp.Tp1012;
            }
            double rms = Math.Sqrt(sum / (Rate / 20));
            min = Math.Min(rms, min); max = Math.Max(rms, max);
        }
        Console.WriteLine($"24 simulated rigs, 1 kHz TP1012 RMS {min:F5}–{max:F5} V");
        check(min > .38 && max < .68 && max > 1.04 * min, "component variations produce a bounded spread at TP1012");
        foreach (var bad in new[] { new AnalogProfile(AmpRail: double.NaN), new(BdiSupply: 0), new(BsebbySupply: 21) })
        {
            try { new SignalChain(48000, analog: bad); throw new Exception("Invalid analog settings accepted."); }
            catch (ArgumentException) { }
        }
        check(true, "unsupported and non-finite rail voltages rejected before playback");
        foreach (int model in new[] { 0, 1, 2 })
        {
            var sound = new Settings(Gate: false, Comp: false, Cab: false, Amp: model == 0, Bdi: model != 0, Output: -30,
                BdiBlend: 1, BdiDrive: 1, BdiLevel: 1, Gain: 10)
            {
                Di = model == 2 ? DiModel.MeowglassBsebby : DiModel.Bdi21,
                Bsebby = new(Drive: 1, Level: 1, Blend: 1)
            };
            float[] Render(AnalogProfile profile)
            {
                var chain = new SignalChain(48000, analog: profile);
                var a = Enumerable.Range(0, 12000).Select(i => (float)(2 * Math.Sin(i * .038))).ToArray();
                chain.Process(a, a, sound);
                return a;
            }
            double Peak(AnalogProfile p) => Render(p).Skip(6000).Max(Math.Abs);
            double nominal = Peak(new()), weaker = Peak(model switch { 0 => new(AmpRail: 12), 1 => new(BdiSupply: 7), _ => new(BsebbySupply: 7) });
            check(weaker < .90 * nominal && weaker > 0, $"reduced supply changes overloaded stage {model} headroom");
            var a = Render(voice);
            check(a.SequenceEqual(Render(voice)) && !a.SequenceEqual(Render(new())) && a.All(float.IsFinite),
                $"repeatable tolerance run for stage {model}");
        }
    }
}
