using System.Numerics;
using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Dsp;

/// <summary>Zero added latency FIR. One cabinet instance per stream.
/// Construct away from the audio thread and publish it through SignalChain.SetCabinet.</summary>
public sealed class Cabinet
{
    const int Block = 128, N = Block * 2;
    readonly float[] head = new float[Block], history = new float[N];
    // Real inputs have Hermitian spectra. Keep only bins 0..N/2, padded
    // to a whole SIMD register. Each partition holds real then imaginary.
    static readonly int Width = Block / Vector<double>.Count + 1;
    static readonly int Stride = 2 * Width;
    readonly Vector<double>[] kernels, inputs;
    readonly Vector<double>[] sum = new Vector<double>[Stride];
    readonly Complex[] work = new Complex[N];
    readonly double[] tail = new double[Block], overlap = new double[Block];
    readonly FourierPlan fft = new(N);
    readonly int capacity;
    int pos, cursor, count;

    public Cabinet(ReadOnlySpan<float> impulse) : this(impulse.Length) => Prepare(impulse);

    public Cabinet(int capacity)
    {
        if (capacity is < 1 or > 192000) throw new ArgumentOutOfRangeException(nameof(capacity));
        this.capacity = capacity;
        int total = ((capacity - 1) / Block) * Stride;
        kernels = new Vector<double>[total];
        inputs = new Vector<double>[total];
        // Touch all pages before activation, including space for longer IRs.
        Array.Clear(kernels);
        Array.Clear(inputs);
    }

    /// <summary>Control thread only. Never call while this cabinet is in use.</summary>
    public void Prepare(ReadOnlySpan<float> impulse)
    {
        if (impulse.Length < 1 || impulse.Length > capacity)
            throw new ArgumentException(Locale.Get("dsp.cabinetLength"));
        for (int i = 0; i < impulse.Length; i++)
            if (!float.IsFinite(impulse[i])) throw new ArgumentException(Locale.Get("dsp.irSample"));
        pos = cursor = 0;
        Array.Clear(head);
        Array.Clear(history);
        Array.Clear(overlap);
        Array.Clear(tail);
        for (int i = 0; i < Math.Min(impulse.Length, Block); i++)
            head[Block - 1 - i] = impulse[i];

        count = (impulse.Length - 1) / Block;
        Array.Clear(inputs, 0, count * Stride);
        for (int i = 0; i < count; i++)
        {
            int start = (i + 1) * Block;
            TransformBlock(impulse.Slice(start, Math.Min(impulse.Length - start, Block)), kernels, i);
        }
    }

    void TransformBlock(ReadOnlySpan<float> samples, Vector<double>[] destination, int slot)
    {
        for (int i = 0; i < samples.Length; i++) work[i] = samples[i];
        Array.Clear(work, samples.Length, N - samples.Length);
        fft.Transform(work);
        var bins = MemoryMarshal.Cast<Vector<double>, double>(destination.AsSpan(slot * Stride, Stride));
        int midpoint = bins.Length / 2;
        for (int k = 0; k <= Block; k++)
        {
            bins[k] = work[k].Real;
            bins[midpoint + k] = work[k].Imaginary;
        }
    }

    public double Tick(float sample)
    {
        history[pos] = history[pos + Block] = sample;
        var dot = Vector<float>.Zero;
        for (int j = 0; j < Block; j += Vector<float>.Count)
            dot += new Vector<float>(history, pos + 1 + j) * new Vector<float>(head, j);
        double y = Vector.Sum(dot) + tail[pos];
        if (++pos == Block)
        {
            pos = 0;
            if (count != 0) NextBlock();
        }
        return y;
    }

    void NextBlock()
    {
        TransformBlock(history.AsSpan(0, Block), inputs, cursor);
        Array.Clear(sum);
        int slot = cursor;
        for (int j = 0; j < count; j++)
        {
            int a = slot * Stride, b = j * Stride;
            for (int i = 0; i < Width; i++)
            {
                var ar = inputs[a + i];
                var ai = inputs[a + i + Width];
                var br = kernels[b + i];
                var bi = kernels[b + i + Width];
                sum[i] += ar * br - ai * bi;
                sum[i + Width] += ar * bi + ai * br;
            }
            if (--slot < 0) slot = count - 1;
        }
        cursor = (cursor + 1) % count;
        var bins = MemoryMarshal.Cast<Vector<double>, double>(sum.AsSpan());
        work[0] = bins[0];
        work[Block] = bins[Block];
        for (int k = 1; k < Block; k++)
        {
            work[k] = new(bins[k], bins[k + bins.Length / 2]);
            work[N - k] = Complex.Conjugate(work[k]);
        }
        fft.Transform(work, inverse: true);
        for (int i = 0; i < Block; i++)
        {
            tail[i] = overlap[i] + work[i].Real / N;
            overlap[i] = work[i + Block].Real / N;
        }
    }
}
