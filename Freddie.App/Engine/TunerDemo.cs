using Freddie.Dsp;

namespace Freddie.App;

// One period of the demo's harmonic waveform and one pluck envelope serve
// every tuning. The callback uses only lookups and precomputed phase steps.
sealed class TunerDemo
{
    const int Size = 16384;
    readonly float[] wave = new float[Size], envelope;
    readonly double[,] steps = new double[TuningNotes.Capacity, BassTuning.Highest + 1];
    readonly int rate;

    public TunerDemo(int rate)
    {
        this.rate = rate;
        envelope = new float[3 * rate];
        for (int i = 0; i < Size; i++)
        {
            double p = 2 * Math.PI * i / Size;
            wave[i] = (float)(.055 * (Math.Sin(p) + .35 * Math.Sin(2 * p) + .18 * Math.Sin(3 * p)));
        }
        for (int i = 0; i < envelope.Length; i++)
        {
            double t = i / (double)rate;
            envelope[i] = (float)(Math.Exp(-t * .78) * Math.Min(1, t * 250));
        }
        // Source stays at A440 so changing the reference moves the meters.
        ReadOnlySpan<int> cents = [-16, 1, 12, 0, -8, 5];
        for (int j = 0; j < cents.Length; j++)
            for (int note = BassTuning.Lowest; note <= BassTuning.Highest; note++)
                steps[j, note] = Size * BassTuning.Hz(note) * Math.Pow(2, cents[j] / 1200.0) / rate;
    }

    public void Fill(TuningNotes tuning, ref int position, Span<float> output)
    {
        Span<int> notes = stackalloc int[6];
        // Play a single low E for chromatic mode.
        int count = tuning == TuningNotes.Chromatic ? 1 : tuning.Count;
        if (count == 1) notes[0] = 28;
        else tuning.CopyTo(notes);
        while (!output.IsEmpty)
        {
            var block = output[..Math.Min(output.Length, envelope.Length - position)];
            block.Clear();
            for (int j = 0; j < count; j++)
            {
                int start = position - j * rate / 60;
                double step = steps[j, notes[j]];
                for (int i = Math.Max(0, -start); i < block.Length; i++)
                    block[i] += envelope[start + i] * wave[(int)((start + i) * step) & (Size - 1)];
            }
            for (int i = Math.Max(0, envelope.Length - position - rate / 8); i < block.Length; i++)
                block[i] *= (envelope.Length - position - i) * 8f / rate;
            position += block.Length;
            if (position == envelope.Length) position = 0;
            output = output[block.Length..];
        }
    }
}
