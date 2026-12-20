using Freddie.Dsp;
using System.Numerics;
using System.Text.Json;

static class BdiTests
{
    public static void Run(Action<bool, string> check)
    {
        const int rate = 48000;
        Settings plain = new(Gate: false, Comp: false, Amp: false, Output: 0, Cab: false);
        Settings pedal = plain with { Bdi = true };
        float[] Sine(int hz, double peak = .003) => Enumerable.Range(0, rate / 3).Select(i => (float)(peak * Math.Sin(2 * Math.PI * i * hz / rate))).ToArray();
        float[] Process(float[] x, Settings s)
        {
            var result = new float[x.Length];
            new SignalChain(rate).Process(x, result, s);
            return result;
        }
        double Rms(float[] y) => Math.Sqrt(y.Skip(y.Length / 2).Average(v => v * v));
        double Response(Settings s, int hz)
        {
            var x = Sine(hz);
            return 20 * Math.Log10(Rms(Process(x, s)) / Rms(x));
        }
        foreach (int hz in new[] { 50, 100, 500, 1000, 5000, 8000 })
            Console.WriteLine($"BDI at {hz} Hz: {Response(pedal, hz):F2} dB, dry {Response(pedal with { BdiBlend = 0 }, hz):F2} dB, wet {Response(pedal with { BdiBlend = 1 }, hz):F2} dB");
        var signal = Sine(90, .12);
        var dry = pedal with { BdiBlend = 0 };
        var wet = pedal with { BdiBlend = 1 };
        check(signal.SequenceEqual(Process(signal, plain with { BdiDrive = 1, BdiTreble = 1, BdiBlend = 1 })), "BDI bypass is transparent");
        check(Rms(Process(signal, pedal with { BdiLevel = 0 })) == 0, "BDI level zero");
        check(Response(pedal with { BdiBass = 1 }, 50) - Response(pedal with { BdiBass = 0 }, 50) > 20, "BDI bass boost/cut");
        check(Response(pedal with { BdiTreble = 1 }, 5000) - Response(pedal with { BdiTreble = 0 }, 5000) > 20, "BDI treble boost/cut");
        check(Response(wet with { BdiPresence = 1 }, 3000) - Response(wet with { BdiPresence = 0 }, 3000) > 10, "BDI presence shapes wet highs");
        check(Response(wet with { BdiDrive = 1 }, 90) - Response(wet with { BdiDrive = 0 }, 90) > 20, "BDI drive gain");
        check(!Process(signal, wet).SequenceEqual(Process(signal, dry)), "BDI blend selects different paths");
        // VR6 is passive. Even at the dry stop C1 has nonzero impedance.
        // Compare the measured wet feedthrough against an independent AC
        // calculation. Subtract two drive settings to cancel the clean path.
        double WetGain(double mix)
        {
            Complex s = Complex.ImaginaryOne * 2 * Math.PI * 90;
            var gd = 1 / (100e3 * mix + 1 / (s * 2.2e-6));
            var gw = 1 / (100e3 * (1 - mix) + 1 / (s * 47e-9));
            return (gw / (gd + gw + 1 / 100e3)).Magnitude;
        }
        double WetDelta(Settings settings)
        {
            var quiet = Sine(90, .0005);
            var low = Process(quiet, settings with { BdiDrive = 0 });
            var high = Process(quiet, settings with { BdiDrive = 1 });
            return Rms(high.Zip(low, (x, y) => x - y).ToArray());
        }
        double measured = 20 * Math.Log10(WetDelta(dry) / WetDelta(wet));
        double expected = 20 * Math.Log10(WetGain(0) / WetGain(1));
        Console.WriteLine($"BDI wet feedthrough at 90 Hz: measured {measured:F2}, predicted {expected:F2} dB");
        check(Math.Abs(measured - expected) < .1, "BDI passive blend matches C1/C12 and VR6/VR4 at both stops");
        double Third(Settings s)
        {
            var y = Process(signal, s);
            return Math.Abs(y.Skip(rate / 6).Select((v, i) => v * Math.Sin(2 * Math.PI * 270 * i / rate)).Average());
        }
        check(Third(wet with { BdiDrive = 1 }) > .0001, "BDI generates harmonics");
        var withGate = wet with { Gate = true, Threshold = -42, BdiLevel = .65, BdiDrive = .9 };
        var quietBass = Sine(90);
        check(Rms(Process(quietBass, withGate with { Gate = false })) > .01 &&
            Rms(Process(quietBass, withGate)) < 1e-8 && Rms(Process(quietBass, withGate with { Input = 12 })) > .01,
            "input gain opens the gate while BDI gain cannot lift a quiet note above threshold");
        double Reduction(Settings settings)
        {
            var path = new SignalChain(rate);
            path.Process(quietBass, new float[quietBass.Length], settings);
            return path.Reduction;
        }
        var compressed = withGate with { Threshold = -65, Comp = true, KneeCenter = -45 };
        var reduction = Reduction(compressed);
        check(reduction > 1 && Reduction(compressed with { Bdi = false }) == 0 &&
            Reduction(compressed with { Drive = true, Dirt = 42, Blend = 1 }) == reduction,
            "compressor responds to BDI output before the Drive pedal");
        check(JsonSerializer.Deserialize<Settings>("{}") == new Settings() && JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(wet)) == wet, "legacy and pedal settings round-trip");

        var chain = new SignalChain(rate);
        var swap = Process(signal, pedal);
        chain.Process(signal, swap, pedal);
        chain.Process(signal, swap, plain);
        check(swap.Skip(480).SequenceEqual(signal.Skip(480)) && Math.Abs(swap[0] - signal[0]) > .0001, "BDI fades back to transparent bypass");
        foreach (int fs in new[] { 8000, 44100, 48000, 96000, 192000 })
        {
            var device = new SignalChain(fs);
            var buffer = new float[256];
            bool stable = true;
            for (int i = 0; i < 500; i++)
            {
                device.Process(signal.AsSpan(i % 90, 256), buffer, pedal with
                {
                    BdiDrive = i % 2,
                    BdiPresence = i % 3 == 0 ? 0 : 1,
                    BdiBass = i % 5 == 0 ? 0 : 1,
                    BdiTreble = i % 7 == 0 ? 1 : 0,
                    BdiBlend = i % 4 == 0 ? 0 : 1,
                    BdiLevel = 1
                });
                stable &= buffer.All(v => float.IsFinite(v) && Math.Abs(v) <= 1);
            }
            check(stable, $"BDI knob sweeps at {fs} Hz");
        }
    }
}
