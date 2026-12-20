namespace Freddie.Dsp;

public enum PedalSlot { Gate, Di, Compressor, Drive }

// The rack follows these same two lists. A slot can host more than one
// model, as long as only one footswitch is visible at a time.
public static class PedalOrder
{
    public static ReadOnlySpan<PedalSlot> Input => [PedalSlot.Gate, PedalSlot.Di, PedalSlot.Compressor];
    public static ReadOnlySpan<PedalSlot> Preamp => [PedalSlot.Drive];
}

// One instance per voice. Process runs in-place on a tile at the stage's
// own rate. No allocation, locks, retained spans or per-sample dispatch.
internal interface IPedal
{
    void Configure(in Settings sound, int rampSamples);
    void Process(Span<double> samples);
    void Flush();
}

internal sealed class Pedalboard
{
    const int FlushInterval = 128;
    readonly IPedal[] input;
    readonly PreampSection preamp;
    readonly Compressor compressor;
    int framesSinceFlush;

    public float Reduction => compressor.Reduction;
    public float ReductionPeak => compressor.ReductionPeak;

    public Pedalboard(int rate, int factor, AnalogProfile analog, int tileSize)
    {
        compressor = new(rate);
        var order = PedalOrder.Input;
        input = new IPedal[order.Length];
        for (int i = 0; i < order.Length; i++)
            input[i] = order[i] switch
            {
                PedalSlot.Gate => new NoiseGate(rate),
                PedalSlot.Di => new DiSlot(rate, factor, analog, tileSize),
                PedalSlot.Compressor => compressor,
                _ => throw new ArgumentOutOfRangeException(nameof(order))
            };

        preamp = new(rate, factor, analog, tileSize);
    }

    public void Configure(in Settings sound, int rampSamples)
    {
        foreach (var pedal in input) pedal.Configure(sound, rampSamples);
        preamp.Configure(sound, rampSamples);
    }

    public void Process(Span<double> samples)
    {
        foreach (var pedal in input) pedal.Process(samples);
        preamp.Process(samples);
        // Visit persistent state periodically, outside the per-sample loops.
        framesSinceFlush += samples.Length;
        if (framesSinceFlush < FlushInterval) return;
        framesSinceFlush -= FlushInterval;
        foreach (var pedal in input) pedal.Flush();
        preamp.Flush();
    }

    public void EndBlock(int frames) => compressor.EndBlock(frames);
}
