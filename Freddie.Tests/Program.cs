using Freddie.Audio;
using Freddie.Dsp;

if (args is ["--oversampling"]) { OversamplingBenchmark.Compare(); return; }
if (args is ["--midi-alsa"]) { MidiInputTests.AlsaLoopback(); return; }
AnalogTests.Run(Check);
TransformerDiTests.Run(Check);
if (args is ["--analog"]) return;
MeowglassTests.Run(Check);
if (args is ["--meowglass"]) return;
MidiInputTests.Run(Check);
WindowsAudioTests.Run();
OversamplingTests.Run(Check);
StreamingTests.Run(Check);
PedalTests.Run(Check);
InputGainTests.Run(Check);
const int rate = 48000;
var dry = new Settings(Gate: false, Comp: false, Amp: false, Output: 0, Master: 0, Gain: 0);
float[] Run(float[] input, Settings settings, float[]? ir = null, int block = 229)
{
    var chain = new SignalChain(rate);
    if (ir != null) chain.SetCabinet(new(ir));
    var result = new float[input.Length];
    for (int i = 0; i < input.Length; i += block)
        chain.Process(input.AsSpan(i, Math.Min(block, input.Length - i)), result.AsSpan(i), settings);
    return result;
}
static void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine($"PASS  {name}");
}
static double Rms(float[] a) => Math.Sqrt(a.Skip(a.Length / 2).Average(x => x * x));
float[] Sine(double hz) => Enumerable.Range(0, rate / 2).Select(i => (float)(.04 * Math.Sin(2 * Math.PI * i * hz / rate))).ToArray();
double Db(double x) => 20 * Math.Log10(x);
double Response(Settings s, double hz) => Db(Rms(Run(Sine(hz), s)) / Rms(Run(Sine(hz), dry with { Amp = true })));

var sine = Sine(80);
Check(sine.SequenceEqual(Run(sine, dry)), "all bypass is bit transparent");
Check(Math.Abs(Db(Rms(Run(sine, dry with { Input = 12 })) / Rms(sine)) - 12) < .001,
    "input gain applies before the rest of the signal chain");
Check(Rms(Run(sine, dry with { Input = 12, Gate = true, Threshold = -20 })) > .08, "input gain drives gate detector");
var overs = new float[] { 1f, -1f, 2f, -.5f, -4f, .5f };
var limited = Run(overs, dry);
Check(limited.SequenceEqual(new float[] { 1, -1, 1, -.25f, -1, .125f }), "limiter catches both polarities and holds gain between peaks");
var hotSignal = Sine(32).Select(x => x * 100).ToArray();
var hotOutput = Run(hotSignal, dry);
Check(hotOutput.SequenceEqual(Run(hotSignal, dry, null, 1)) && hotOutput.Max(Math.Abs) <= 1, "limiting is independent of callback size");
Check(Math.Abs(Rms(hotOutput) - Math.Sqrt(.5)) < .0001, "sustained bass retains its sine shape under limiting");
var hotFinal = dry with { Output = 12, Eq = new EqSettings { Enabled = true, Trim = 12 } };
Check(Run([.04f, .01f], hotFinal, [2f]).SequenceEqual(new float[] { 1, .25f }), "limiter follows IR, post EQ and output gain");
foreach (int fs in new[] { 8000, 44100, 48000, 96000, 192000 })
{
    var safety = new SignalChain(fs);
    float[] peaks = [1, -1];
    safety.Process(peaks, peaks, dry);
    Check(!safety.LimiterLight && safety.OutputPeak == 1, $"full scale without reduction leaves LIM off at {fs} Hz");
    peaks[0] = -2;
    safety.Process(peaks, peaks, dry);
    Check(safety.LimiterLight && safety.OutputPeak == 1 && peaks[0] == -1 && peaks[1] == -.5f, $"negative peak lights LIM and meters after gain reduction at {fs} Hz");
    var recover = Enumerable.Repeat(.5f, fs / 4).ToArray();
    safety.Process(recover, recover, dry);
    Check(safety.LimiterLight && recover[fs / 50] == .25f && recover[fs / 10] > .25f && recover[^1] is > .47f and < .5f,
        $"peak hold and smooth release at {fs} Hz");
    var rest = Enumerable.Repeat(.5f, fs * 2).ToArray();
    safety.Process(rest, rest, dry);
    Check(!safety.LimiterLight && rest[^1] == .5f, $"limiter returns to unity and clears lamp at {fs} Hz");
}
var flatEq = new EqSettings { Enabled = true };
Check(sine.SequenceEqual(Run(sine, dry with { Eq = flatEq })), "flat post EQ is bit transparent");
var boosted = flatEq with { Band2 = new(80, 1, 9), Trim = -3 };
Check(Math.Abs(Db(Rms(Run(sine, dry with { Eq = boosted }, [.5f])) / Rms(sine)) - (6 + Db(.5))) < .001,
    "post EQ and trim process cabinet output");
Check(sine.SequenceEqual(Run(sine, dry with { Eq = boosted with { Enabled = false } })), "EQ bypass includes trim");
foreach (var shape in Enum.GetValues<EqShape>())
{
    var band = new EqBand(400, .8, 8, shape);
    var design = EqFilter.Design(band, rate);
    var eqSound = dry with { Eq = flatEq with { Band4 = band } };
    foreach (int hz in new[] { 80, 400, 4000 })
    {
        var tone = Sine(hz);
        double measured = Db(Rms(Run(tone, eqSound)) / Rms(tone));
        double expected = design.ResponseDb(hz, rate);
        Check(expected < -100 ? measured < -100 : Math.Abs(measured - expected) < .002, $"EQ {shape} matches graph at {hz} Hz");
    }
}
var allBands = boosted with { Band1 = flatEq.Band1 with { Enabled = true }, Band8 = flatEq.Band8 with { Enabled = true } };
for (int i = 1; i < 7; i++) allBands = allBands.WithBand(i, allBands[i] with { Gain = i % 2 == 0 ? 3 : -4 });
var eqSignal = dry with { Eq = allBands };
Check(Run(sine, eqSignal, null, 1).SequenceEqual(Run(sine, eqSignal, null, 257)), "eight EQ bands independent of callback size");
foreach (int fs in new[] { 8000, 44100, 192000 })
{
    var sweeps = new SignalChain(fs);
    var buf = new float[97];
    for (int i = 0; i < 220; i++)
    {
        var band = new EqBand(i % 2 == 0 ? 20 : 20000, i % 3 == 0 ? .1 : 12, i % 5 == 0 ? 24 : -24, (EqShape)(i % 6));
        sweeps.Process(sine.AsSpan(i, buf.Length), buf, eqSignal with { Eq = allBands with { Band4 = band, Enabled = i % 7 != 0 } });
        if (!buf.All(float.IsFinite)) throw new Exception("Non-finite EQ sweep");
    }
    sweeps.Process(sine, buf = new float[sine.Length], dry);
    Check(sine.TakeLast(100).SequenceEqual(buf.TakeLast(100)), $"rapid EQ changes settle to bypass at {fs} Hz");
}
var step = Enumerable.Repeat(.5f, rate).ToArray();
Check(Rms(Run(sine, dry with { Gate = true, Threshold = -20 })) == 0, "gate rejects noise");
Check(Math.Abs(Rms(Run(sine, dry with { Gate = true })) - Rms(sine)) < 1e-6, "gate holds bass waveform");
var decay = Run(step.Concat(new float[rate].Select(_ => .001f)).ToArray(), dry with { Gate = true, Threshold = -40, Hold = 50, Release = 40 });
Check(decay[rate + 1200] > .00099 && decay[rate + 12000] < .00001, "gate hold and release");
var comp = Run(step, dry with { Comp = true, Makeup = 0, KneeCenter = -20, Ratio = 4 });
Check(Math.Abs(Db(comp[^1]) - (-20 + (Db(.5) + 20) / 4)) < .001 && comp[0] > .49, "compressor transfer and attack");
var metered = new SignalChain(rate);
var compression = dry with { Comp = true, Makeup = 6, KneeCenter = -20, Ratio = 4, Attack = .1, Recovery = 5 };
var meterBlock = Enumerable.Repeat(.5f, 4800).ToArray();
metered.Process(meterBlock, meterBlock, compression);
Check(Math.Abs(metered.Reduction - (20 + Db(.5)) * .75) < .001, "reduction in dB excludes makeup gain");
var peak = metered.ReductionPeak;
Array.Clear(meterBlock);
metered.Process(meterBlock, meterBlock, compression);
Check(metered.Reduction == 0 && peak > 10 && metered.ReductionPeak == peak, "short gain reduction persists on the peak marker after release");
for (int i = 0; i < 10; i++) metered.Process(meterBlock, meterBlock, compression);
Check(metered.ReductionPeak == 0, "gain reduction peak marker decays back to zero");
Array.Fill(meterBlock, .5f);
metered.Process(meterBlock, meterBlock, compression);
metered.Process(meterBlock, meterBlock, dry);
Check(metered.Reduction == 0 && metered.ReductionPeak == 0, "compressor bypass clears both reduction readings");
Check(Run(sine, dry with { Drive = true, Blend = 0 }).SequenceEqual(sine), "drive blend zero");
var driven = Run(sine, dry with { Drive = true, Dirt = 32, Blend = 1 });
Check(Math.Abs(driven.Skip(12000).Select((x, i) => x * Math.Sin(2 * Math.PI * i * 240 / rate)).Average()) > .001, "drive creates third harmonic");
var amp = dry with { Amp = true };
var direct = Run(sine, amp);
var rawAmp = Run(sine, amp, [1f]);
var transformer = new TransformerDi(rate);
Check(direct.SequenceEqual(Run(sine, amp with { Cab = false }, [.5f])) &&
    direct.SequenceEqual(Run(sine, amp with { Mix = 0 }, [.5f], 1)) &&
    direct.Zip(rawAmp, (d, x) => Math.Abs(d - transformer.Tick(x))).Max() < 1e-7,
    "no IR, cabinet bypass and zero mix all use the post-amp transformer DI");
var halfway = Run(sine, amp with { Mix = .5 }, [.5f]);
Check(halfway.Select((y, i) => Math.Abs(y - (.5 * direct[i] + .25 * rawAmp[i]))).Max() < 1e-7,
    "cabinet mix blends the transformer DI with a separate speaker feed");
Check(Math.Abs(Db(Rms(Run(Sine(1000), amp)) / Rms(Sine(1000)))) < .1, "centered preamp at 1 kHz");
foreach (var (name, hz, boost, cut) in new (string, double, Settings, Settings)[]{
    ("bass",40,amp with {Bass=1},amp with {Bass=-1}),
    ("low mid",830,amp with {LoMid=1},amp with {LoMid=-1}),
    ("high mid",1010,amp with {HiMid=1},amp with {HiMid=-1}),
    ("treble",10000,amp with {Treble=1},amp with {Treble=-1})})
{
    double up = Response(boost, hz), down = Response(cut, hz);
    Check(up > 6 && down < -6, $"{name} at {hz} Hz, {up:F2}/{down:F2} dB");
}
Check(Response(amp with { Bright = true }, 8000) > 6 && Response(amp with { Bright = true }, 80) < .1, "Bright shelf");
Check(Response(amp with { Deep = true }, 40) > 5 && Response(amp with { Deep = true }, 5000) < .1, "Deep shelf");
var rand = new Random(117);
float[] Noise(int n) => Enumerable.Range(0, n).Select(_ => (float)(.05 * (rand.NextDouble() - .5))).ToArray();
var source = Noise(5000);
foreach (int size in new[] { 1, 127, 128, 129, 255, 256, 257, 1349 })
{
    var ir = Noise(size);
    var result = Run(source, dry, ir);
    double max = 0;
    for (int i = 0; i < source.Length; i++)
    {
        double expected = 0;
        for (int j = 0; j <= i && j < size; j++) expected += source[i - j] * ir[j];
        max = Math.Max(max, Math.Abs(result[i] - expected));
    }
    Check(max < 1e-7, $"{size}-tap IR matches direct FIR, error {max:E2}");
}
// Reusing the spare slot must not leak the previous IR's history or tail.
var slot = new Cabinet(rate);
var dense = Noise(rate);
slot.Prepare(dense);
double irError = 0;
for (int i = 0; i < rate; i++)
    irError = Math.Max(irError, Math.Abs(slot.Tick(i == 0 ? 1 : 0) - dense[i]));
Check(irError < 1e-7, "one-second dense IR reconstructs every sample");
slot.Prepare([.25f]);
Check(slot.Tick(1) == .25 && Enumerable.Range(0, 1024).All(_ => slot.Tick(0) == 0), "IR reuse clears previous history");
var full = new Settings(Drive: true, Deep: true, HiMid: .5, LoMid: -.8, Treble: 1, Bass: .7);
var cab = Impulses.Studio(rate);
Check(Run(sine, full, cab, 1).SequenceEqual(Run(sine, full, cab, 512)), "block size independence");
var filtered = Run(sine, full, [0, .5f]);
Check(filtered.Skip(1).Zip(Run(sine, full, [1f]), (a, b) => Math.Abs(a - .5 * b)).Max() < 1e-7, "IR follows nonlinear amp");
string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
try
{
    using (var file = new WaveOutput(temp, rate)) file.Write(source);
    using var reader = new WaveInput(temp);
    float[] copy = new float[reader.Frames];
    Check(reader.Rate == rate && reader.Read(copy) == source.Length && source.SequenceEqual(copy), "float WAV round trip");
    Check(Impulses.Load(temp, rate / 2).Length == source.Length / 2, "IR sample rate conversion");
}
finally { File.Delete(temp); }
var dsp = new SignalChain(rate);
dsp.SetCabinet(new(cab));
var buffer = Noise(128);
for (int i = 0; i < 500; i++) dsp.Process(buffer, buffer, full);
long before = GC.GetAllocatedBytesForCurrentThread();
long start = System.Diagnostics.Stopwatch.GetTimestamp();
for (int i = 0; i < 3750; i++)
{
    source.AsSpan(0, 128).CopyTo(buffer);
    dsp.Process(buffer, buffer, full);
}
long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
Console.WriteLine($"10 s processed in {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} ms");
Check(bytes == 0, $"steady-state allocation {bytes} bytes");

// Parameter changes and IR swaps must also work mid-stream.
var swapped = new SignalChain(rate);
var constant = Enumerable.Repeat(.25f, 2000).ToArray();
swapped.Process(constant, constant, dry);
swapped.SetCabinet(new Cabinet([-.5f]));
swapped.Process(constant, constant, dry);
Check(Math.Abs(constant[0] - .25) < .001 && constant[^1] == -.125f, "warm IR replacement crossfade");
var rates = new[] { 44100, 48000, 96000, 192000 };
foreach (int fs in rates)
{
    var streaming = new SignalChain(fs);
    streaming.SetCabinet(new Cabinet(Impulses.Studio(fs)));
    var scratch = new float[513];
    bool valid = true;
    for (int i = 0; i < 300; i++)
    {
        var controls = full with
        {
            Gain = 25,
            LoMid = i % 2 == 0 ? 1 : -1,
            HiMid = i % 3 == 0 ? 1 : -1,
            Bass = i % 5 == 0 ? 1 : -1,
            Treble = i % 7 == 0 ? 1 : -1,
            Drive = i % 2 == 0,
            Cab = i % 11 != 0
        };
        streaming.Process(source.AsSpan(0, 513), scratch, controls);
        valid &= scratch.All(x => float.IsFinite(x) && Math.Abs(x) <= 1);
    }
    Check(valid, $"extreme tone automation at {fs} Hz");
}

if (args.Contains("--jack"))
{
    using var send = new PipeWireJack();
    using var receive = new PipeWireJack();
    Console.WriteLine($"{send.Rate} Hz, {send.BufferSize} frames, {send.Inputs.Length} sources, {send.Outputs.Length} destinations");
    int received = 0;
    var chain = new SignalChain(send.Rate);
    chain.SetCabinet(new(Impulses.Studio(send.Rate)));
    var test = Demo.Generate(send.Rate);
    int pos = 0;
    send.Start((_, o) =>
    {
        for (int i = 0; i < o.Length; i++) o[i] = test[pos++ % test.Length];
        chain.Process(o, o, full);
    }, null);
    receive.Start((i, o) =>
    {
        o.Clear();
        foreach (float x in i)
            if (Math.Abs(x) > .001) { Interlocked.Increment(ref received); break; }
    }, send.OutputName);
    Check(SpinWait.SpinUntil(() => Volatile.Read(ref received) > 5, 3000) && !send.Failed && !receive.Failed,
        "live PipeWire JACK loopback between isolated clients");
}
TunerTests.Run(Check);
BdiTests.Run(Check);
