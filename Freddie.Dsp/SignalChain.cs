using Freddie.Localization;

namespace Freddie.Dsp;

/// <summary>Single audio thread, mono float blocks of any length. Input and output
/// can be the same span. Control changes are picked up at block boundaries.</summary>
public sealed class SignalChain
{
    /// <summary>Shared nominal voltage reference for the pedal and amp.
    /// This models the instrument, independent of the interface gain.</summary>
    public const double VoltsPerFullScale = 1;

    const int Tile = 32;
    readonly double[] block = new double[Tile];
    readonly Pedalboard pedals;
    readonly TransformerDi transformer;
    readonly ParametricEq eq;
    readonly SpeakerDynamics speaker;
    readonly OutputLimiter limiter;
    volatile bool limiterLight;
    Settings? applied;
    Cabinet? active, previous;
    volatile Cabinet? requested, settled;
    // Release the previous buffer to the control thread only after the last
    // crossfade sample. The publisher waits for its last request to settle.
    public Cabinet? SettledCabinet => settled;
    Ramp input, output, diMix, cabMix, change;
    int fading;
    float inputPeak, outputPeak;
    public int Rate { get; }
    public int Factor { get; }
    public float InputPeak => Volatile.Read(ref inputPeak);
    public float OutputPeak => Volatile.Read(ref outputPeak);
    public bool LimiterLight => limiterLight;
    public float ReductionPeak => pedals.ReductionPeak;
    public float Reduction => pedals.Reduction;

    public SignalChain(int sampleRate, int oversampling = 0, AnalogProfile? analog = null)
    {
        if (sampleRate is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        analog ??= new();
        analog.Validate();
        Rate = sampleRate;
        Factor = Oversampling.Resolve(Rate, oversampling);
        pedals = new(Rate, Factor, analog, Tile);
        transformer = new(Rate);
        eq = new(Rate);
        speaker = new(Rate);
        limiter = new(Rate);
    }

    public void SetCabinet(Cabinet? cabinet) => requested = cabinet;

    // Audio thread only, for an inaudible live slot being disarmed.
    public void DetachCabinet()
    {
        applied = null;
        requested = active = previous = null;
        fading = 0;
        settled = null;
    }

    void Configure(Settings s, bool recall)
    {
        int n = applied == null ? 0 : Rate / (recall ? 1000 : 100);
        pedals.Configure(s, n);
        if (applied == null || applied.Value.Eq != s.Eq) eq.Configure(s.Eq, n);
        input.Set(Level.Linear(s.Input), n);
        output.Set(Level.Linear(s.Output), n);
        diMix.Set(s.Amp ? 1 : 0, n);
        speaker.Set(s.Designer.Enabled ? s.Designer.Dynamics : 0, n);
        cabMix.Set(s.Cab ? s.Mix : 0, n);
        applied = s;
    }

    public void Process(ReadOnlySpan<float> source, Span<float> destination, Settings settings, bool recall = false)
    {
        if (destination.Length < source.Length) throw new ArgumentException(Locale.Get("dsp.block"));
        var next = requested;
        if (next != active && fading == 0)
        {
            previous = active;
            active = next;
            fading = applied == null ? 0 : Rate / 50;
            if (fading == 0) settled = active;
            change.Set(0, 0);
            change.Set(1, fading);
        }
        if (settings != applied) Configure(settings, recall);

        float decay = (float)Math.Exp(-source.Length / (.22 * Rate));
        float ip = inputPeak * decay, op = outputPeak * decay;
        for (int start = 0; start < source.Length; start += Tile)
        {
            int n = Math.Min(Tile, source.Length - start);
            var tile = block.AsSpan(0, n);
            for (int i = 0; i < n; i++)
            {
                // Preserve peaks above unity. Each active circuit limits its own
                // internal voltages. Only the final limiter enforces digital full scale.
                double x = (float.IsFinite(source[start + i]) ? source[start + i] : 0) * input.Tick();
                ip = Math.Max(ip, (float)Math.Abs(x));
                tile[i] = x;
            }
            pedals.Process(tile);
            for (int i = 0; i < n; i++)
            {
                double x = tile[i];
                // Keep the DI warm while the cabinet is soloed. A missing IR
                // (including --ir off) uses the same tap as cabinet bypass.
                double direct = Level.Blend(x, transformer.Tick(x), diMix.Tick());
                float feed = (float)speaker.Tick(x);
                double wet = active?.Tick(feed) ?? direct;
                if (fading > 0)
                {
                    wet = Level.Blend(previous?.Tick(feed) ?? direct, wet, change.Tick());
                    if (--fading == 0) { previous = null; settled = active; }
                }
                double mix = cabMix.Tick();
                x = eq.Tick(mix == 1 ? wet : Level.Blend(direct, wet, mix)) * output.Tick();
                x = limiter.Tick(x);
                op = Math.Max(op, (float)Math.Abs(x));
                destination[start + i] = (float)x;
            }
        }
        Volatile.Write(ref inputPeak, ip);
        Volatile.Write(ref outputPeak, op);
        limiterLight = limiter.Light;
        transformer.Flush();
        pedals.EndBlock(source.Length);
    }
}
