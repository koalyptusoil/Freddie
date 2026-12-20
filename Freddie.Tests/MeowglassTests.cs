using Freddie.Dsp;
using System.Text.Json;

static class MeowglassTests
{
    const int Rate = 48000;
    static readonly Settings pedal = new Settings(Gate: false, Comp: false, Amp: false, Cab: false, Bdi: true, Output: -24)
        { Di = DiModel.MeowglassBsebby };

    static float[] Tone(double hz, double peak)
    {
        var x = new float[12000];
        for (int i = 0; i < x.Length; i++) x[i] = (float)(peak * Math.Sin(2 * Math.PI * hz * i / Rate));
        return x;
    }

    static float[] Render(BsebbySettings knobs, double hz, double peak)
    {
        var x = Tone(hz, peak);
        new SignalChain(Rate).Process(x, x, pedal with { Bsebby = knobs });
        return x;
    }

    static double Response(BsebbySettings knobs, double hz)
    {
        var samples = Render(knobs, hz, .00001);
        return 10 * Math.Log10(samples.Skip(samples.Length / 2).Average(v => v * v));
    }

    public static void Run(Action<bool, string> check)
    {
        var old = JsonSerializer.Deserialize<Settings>("""{"Bdi":true,"BdiLevel":0.7}""");
        old.Validate();
        check(old.Di == DiModel.Bdi21 && old.Bdi && old.BdiLevel == .7 && old.Bsebby == new BsebbySettings(),
            "older DI presets retain BDI-21 with independent Meowglass defaults");
        var dry = new BsebbySettings(Blend: 0);
        var wet = new BsebbySettings(Blend: 1);
        foreach (var bad in new[] { pedal with { Di = (DiModel)8 }, pedal with { Bsebby = new(Attack: (Voicing)3) },
            pedal with { Bsebby = new(LowMidHz: 400) }, pedal with { Bsebby = new(HighMidHz: 500) },
            pedal with { Bsebby = new(Blend: double.NaN) } })
        {
            try { bad.Validate(); throw new Exception("Bad pedal setting accepted"); }
            catch (ArgumentException) { }
        }
        check(true, "invalid pedal, mid frequencies, voicings and non-finite knob values rejected");
        check(Render(dry, 80, .12).SequenceEqual(Render(dry with { Drive = 1, Level = 1, Grunt = Voicing.Boost }, 80, .12)),
            "clean blend is independent of saturation and level");
        check(Render(wet with { Level = 0 }, 140, .1).All(x => x == 0), "level silences the fully wet path");
        check(Response(wet with { Drive = 1 }, 500) - Response(wet with { Drive = 0 }, 500) > 20,
            "C100k drive sweeps the feedback gain");
        check(Response(wet with { Level = 1 }, 100) > Response(wet, 100) + 12,
            "A100k level changes the wet signal");
        double[] grunt = Enum.GetValues<Voicing>().Select(mode => Response(wet with { Grunt = mode }, 50)).ToArray();
        double[] attack = Enum.GetValues<Voicing>().Select(mode => Response(wet with { Attack = mode }, 5000)).ToArray();
        check(grunt[0] + 6 < grunt[1] && grunt[1] + 3 < grunt[2], "Grunt cut, flat and boost increase 50 Hz drive");
        check(attack[0] + 2 < attack[1] && attack[1] + 2 < attack[2], "Attack cut, flat and boost increase 5 kHz drive");
        check(Response(dry with { Bass = 1 }, 50) > Response(dry with { Bass = 0 }, 50) + 15 &&
            Response(dry with { Treble = 1 }, 8000) > Response(dry with { Treble = 0 }, 8000) + 15,
            "Baxandall bass and treble affect the blended signal");
        foreach (int hz in new[] { 250, 500, 1000, 750, 1500, 3000 })
        {
            double Db(double amount, int f) => Response(hz is 250 or 500 or 1000
                ? dry with { LowMid = amount, LowMidHz = hz }
                : dry with { HighMid = amount, HighMidHz = hz }, f);
            double boost = Db(1, hz) - Db(.5, hz);
            check(boost > 10 && Db(.5, hz) - Db(0, hz) > 10 &&
                  boost > Db(1, hz / 2) - Db(.5, hz / 2) && boost > Db(1, hz * 2) - Db(.5, hz * 2),
                $"Meowglass {hz} Hz mid switch targets its own octave");
        }
        var hot = wet with { Drive = 1, Level = .25 };
        double quiet = Render(hot, 128, .025).Max(Math.Abs);
        double loud = Render(hot, 128, .25).Max(Math.Abs);
        check(quiet > .0001 && loud > .0001 && loud < 8 * quiet,
            "JFET and inverter path compresses peaks as the input increases");
        foreach (int factor in new[] { 1, 2, 4, 8 })
        {
            var x = Tone(90, .075);
            var y = new float[x.Length];
            var voice = new SignalChain(Rate, factor);
            voice.Process(x, y, pedal);
            var other = new SignalChain(Rate, factor);
            var z = (float[])x.Clone();
            for (int offset = 0; offset < z.Length; offset += 61)
            {
                var segment = z.AsSpan(offset, Math.Min(61, z.Length - offset));
                other.Process(segment, segment, pedal);
            }
            check(y.SequenceEqual(z) && y.Max(Math.Abs) > .001, $"{factor}x Meowglass is block-independent and audible");
            var bypass = pedal with { Bdi = false, Output = 0 };
            voice.Process(x, y, bypass);
            check(x.AsSpan(480).SequenceEqual(y.AsSpan(480)), $"{factor}x shared footswitch fades to exact bypass");
            voice.Process(new float[4096], y, pedal);
            check(y.AsSpan(0,4096).ToArray().All(v => Math.Abs(v) < 1e-10), $"{factor}x Meowglass clears history after bypass");
        }
        var tone = Tone(100, .07);
        var a = new SignalChain(Rate);
        var b = new SignalChain(Rate);
        var bdi = pedal with { Di = DiModel.Bdi21 };
        var p = new float[1024]; var q = new float[1024];
        a.Process(tone.AsSpan(0,1024), p, bdi); b.Process(tone.AsSpan(0,1024), q, bdi);
        a.Process(tone.AsSpan(1024,1024), p, pedal); b.Process(tone.AsSpan(1024,1024), q, bdi);
        check(Math.Abs(p[0]-q[0]) < .001 && !p.AsSpan(480).SequenceEqual(q.AsSpan(480)),
            "DI swap starts at the running pedal and crossfades to a distinct model");
        foreach (int rate in new[] {8000, 44100, 48000, 96000, 192000})
        {
            var m = new Meowglass(rate * Oversampling.Resolve(rate, 0));
            bool bounded = true;
            for (int i = 0; i < 130; i++)
            {
                double t = i % 2;
                m.Configure(new(1-t,t,.7,t,1-t,t,1-t,(Voicing)(i%3),(Voicing)(i/2%3),t==0?250:1000,t==0?3000:750), i==0?0:121);
                for (int j=0; j<257; j++)
                {
                    double output = m.Tick(20 * Math.Sin(.023 * (257*i+j)));
                    bounded &= double.IsFinite(output) && Math.Abs(output) < 6.01;
                }
            }
            check(bounded, $"Meowglass raw stages remain bounded under hot switch and knob sweeps at {rate} Hz");
        }
    }
}
