using System.Numerics;
using Freddie.App;
using Freddie.Dsp;
using static TestAssert;

static class CabinetDesignerTests
{
    public static void Run()
    {
        var source = new DesignerSources();
        var renderer = new CabinetDesigner(source, 48000);
        var design = new CabDesign(Enabled: true) { A = new(Microphone.MD421, .2) };
        var anchor = renderer.Render(design);
        if (source.HasMeasurements)
        {
            var original = source.Speaker(design.Box, design.A.Mic, 1, 48000);
            double worst = Frequencies().Max(f => Math.Abs(Db(original, f) - Db(anchor, f)));
            Check(worst < .2, $"close mic reproduces source magnitude within {worst:F3} dB at 50–6000 Hz");
            CheckInterpolation(source);
        }
        else
        {
            var boxes = Enum.GetValues<SpeakerBox>().Select(box => source.Speaker(box, design.A.Mic, 1, 48000)).ToArray();
            Check(boxes.All(wave => wave.Length > 0 && boxes.Count(other => wave.SequenceEqual(other)) == 1),
                "all six modeled cabinets use distinct bundled responses");
        }
        var pair = design with { Dual = true, B = design.A, Blend = .5 };
        Check(renderer.Render(pair).SequenceEqual(anchor) && renderer.Render(pair with { Invert = true }).All(v => v == 0),
            "identical mics sum to unity and null exactly at opposite polarity");
        void Changes(CabDesign alternate, string name)
        {
            var a = renderer.Render(alternate);
            Check(!anchor.SequenceEqual(a) && a.All(float.IsFinite), $"designer changes {name}");
        }
        Changes(design with { A = design.A with { Position = .201 } }, "sub-inch position");
        Changes(design with { A = design.A with { Angle = 30 } }, "off-axis response");
        Changes(design with { A = design.A with { DistanceCm = 30 } }, "proximity");
        Changes(pair with { DelayMs = -.375 }, "fractional time trim");
        var far = pair with { B = pair.B with { DistanceCm = 55 } };
        Check(!renderer.Render(far).SequenceEqual(renderer.Render(far with { Align = false })), "automatic alignment removes relative flight time");
        var room = renderer.Render(design with { Room = .9 });
        var wood = renderer.Render(design with { Room = .9, Wall = StudioWall.Wood });
        Check(!wood.SequenceEqual(room) && room.Skip(anchor.Length).Any(x => Math.Abs(x) > 1e-7)
            && Math.Abs(anchor[0] - room[0]) < 1e-6, "two measured room tails preserve the direct onset");
        Check(renderer.Render(design with { Port = 1 }).SequenceEqual(anchor), "sealed cabinet ignores port");
        foreach (var box in Enum.GetValues<SpeakerBox>())
        {
            var d = design with { Box = box };
            var dry = renderer.Render(d);
            if (d.Ported) Check(!renderer.Render(d with { Port = .4 }).SequenceEqual(dry), $"{box} port contributes");
            var array = Enum.GetValues<Microphone>().Where(m => box != SpeakerBox.Faital || m != Microphone.RE20)
                .Select(m => renderer.Render(d with { A = new(m, .93, 60, 60), Port = .3 })).ToArray();
            Check(array.All(a => a.All(float.IsFinite) && a.Max(Math.Abs) is > .001f and < 1f)
                && array.Select(a => a[1]).Distinct().Count() == array.Length, $"{box} supports all listed microphones at the rim");
        }
        foreach (int rate in new[] { 8000, 44100, 96000, 192000 })
        {
            var x = new CabinetDesigner(source, rate).Render(far with { Room = 1, Box = SpeakerBox.Kappalite, Port = .2 });
            Check(x.Length <= rate / 4 && x.All(float.IsFinite) && x.Max(Math.Abs) > .001, $"dual mics and room at {rate} Hz");
        }

        var settings = new Settings { Designer = far with { Dynamics = .65, Room = .3 } };
        string json = PresetJson.Serialize(new SavedTone(settings, "missing.wav"));
        var saved = PresetJson.Tone(json, null, s => s);
        Check(saved.Tone.Sound == settings && !PresetJson.Serialize(new Settings()).Contains("Design"),
            "designer JSON round trips without changing legacy defaults");
        Check(RenderCommand.Parse(["--settings", "a", "--ir", "off"], _ => saved).Sound.Designer == default &&
              RenderCommand.Parse(["--settings", "a"], _ => saved).Sound == settings,
            "offline tone selects designer unless the command line overrides it");
        foreach (var bad in new[] { design with { Room = double.NaN }, design with { A = new(Position: -1.01) },
            design with { Box = SpeakerBox.Faital, B = new(Microphone.RE20) } })
        {
            try { (settings with { Designer = bad }).Validate(); throw new Exception("Invalid designer accepted"); }
            catch (ArgumentException) { }
        }
        Check(true, "out-of-range positions, unavailable mics and non-finite values rejected");
        CheckDynamics(settings, room);
    }

    static IEnumerable<double> Frequencies() => Enumerable.Range(0, 84).Select(i => 50 * Math.Pow(120, i / 83.0));

    static double Db(float[] impulse, double hz)
    {
        var w = Complex.FromPolarCoordinates(1, -Math.Tau * hz / 48000);
        Complex z = 0;
        for (int i = impulse.Length - 1; i >= 0; i--) z = z * w + impulse[i];
        return 20 * Math.Log10(z.Magnitude);
    }

    // Withhold one real capture and make the compiler use its neighbors
    // as anchors. Compare level-independent spectral shape to the withheld mic.
    sealed class Neighbors(ICabinetSources source, int target) : ICabinetSources
    {
        public float[] Speaker(SpeakerBox box, Microphone mic, int? inches, int rate) =>
            source.Speaker(box, mic, target + (inches == 0 ? -1 : 1), rate);
        public float[] Room(StudioWall wall, int rate) => throw new NotSupportedException();
    }

    static void CheckInterpolation(ICabinetSources source)
    {
        var errors = new List<double>();
        foreach (int target in new[] { 1, 2 })
        {
            var compiler = new CabinetDesigner(new Neighbors(source, target), 48000);
            foreach (var box in new[] { SpeakerBox.SC10, SpeakerBox.Kappalite, SpeakerBox.Faital })
                foreach (var mic in Enum.GetValues<Microphone>())
                {
                    if (box == SpeakerBox.Faital && mic == Microphone.RE20) continue;
                    var d = new CabDesign(Enabled: true, Box: box);
                    var actual = source.Speaker(box, mic, target, 48000);
                    var prediction = compiler.Render(d with { A = new(mic, 1.27 / d.RadiusCm) });
                    var diff = Frequencies().Select(f => Db(prediction, f) - Db(actual, f)).ToArray();
                    double mean = diff.Average();
                    errors.AddRange(diff.Select(value => Math.Abs(value - mean)));
                }
        }
        errors.Sort();
        double p95 = errors[errors.Count * 95 / 100];
        Check(errors.Count == 22 * 84 && errors.Average() < .75 && p95 < 2.5,
            $"22 held-out mic positions, absolute spectral error mean {errors.Average():F2} dB, P95 {p95:F2} dB, worst {errors[^1]:F2} dB");
    }

    static void CheckDynamics(Settings settings, float[] ir)
    {
        var chain = new SignalChain(48000);
        chain.SetCabinet(new Cabinet(ir));
        var dry = new SignalChain(48000);
        dry.SetCabinet(new Cabinet(ir));
        var input = Enumerable.Range(0, 512).Select(i => (float)(.7 * Math.Sin(Math.Tau * i / 512))).ToArray();
        var output = new float[512];
        var compare = new float[512];
        var s = settings with { Amp = false, Comp = false, Gate = false, Output = -12 };
        for (int i = 0; i < 80; i++)
        {
            chain.Process(input, output, s);
            dry.Process(input, compare, s with { Designer = default });
        }
        Check(output.Max(Math.Abs) < compare.Max(Math.Abs) && output.Max(Math.Abs) > .001, "excursion and heating reduce sustained loud tones");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 120; i++) chain.Process(input, output, s);
        Check(GC.GetAllocatedBytesForCurrentThread() == before, "dual mic room and dynamics allocate zero bytes in steady playback");
    }
}
