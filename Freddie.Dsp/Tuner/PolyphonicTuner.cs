using System.Numerics;
using Freddie.Localization;

namespace Freddie.Dsp;

/// <summary>One audio producer calls Push. A separate consumer calls Measure
/// on the latest snapshot. No FFT, locks or allocation in the audio callback.</summary>
public sealed partial class PolyphonicTuner
{
    public const int MeasurementMilliseconds = 100;
    const int MeasurementsPerSecond = 1000 / MeasurementMilliseconds;
    const int Size = 8192, Mask = Size - 1;
    readonly int sampleRate, stride;
    readonly double hzPerBin;
    readonly double[] ring = new double[Size], history, window, recent;
    readonly double[] first, second, third;
    readonly Complex[] spectrum = new Complex[Size];
    readonly double[] amplitude = new double[Size / 2];
    readonly FourierPlan fft = new(Size);
    double a, b, c;
    int index;
    long publishedFrames;

    public PolyphonicTuner(int sampleRate)
    {
        if (sampleRate is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        this.sampleRate = sampleRate;
        stride = sampleRate / 2000;
        first = new double[stride]; second = new double[stride]; third = new double[stride];
        double rate = sampleRate / (double)stride;
        hzPerBin = rate / Size;
        recent = Blackman((int)Math.Round(3 * rate / MeasurementsPerSecond));
        window = Blackman((int)Math.Round(7 * rate / MeasurementsPerSecond));
        history = new double[window.Length];
    }

    static double[] Blackman(int length)
    {
        var weights = new double[length];
        for (int i = 0; i < length; i++)
        {
            double t = 2 * Math.PI * i / (length - 1);
            weights[i] = .42 - .5 * Math.Cos(t) + .08 * Math.Cos(2 * t);
        }
        return weights;
    }

    // Producer only. Discard earlier notes without reallocating the FFT or ring.
    public void ResetCapture()
    {
        Volatile.Write(ref publishedFrames, 0);
        Array.Clear(ring);
        Array.Clear(first); Array.Clear(second); Array.Clear(third);
        a = b = c = 0;
        index = 0;
        Interlocked.Increment(ref capture);
    }

    public void Push(ReadOnlySpan<float> input)
    {
        long frames = publishedFrames;
        long end = frames / stride;
        // Three cascaded moving averages suppress aliases before downsampling.
        foreach (float sample in input)
        {
            double x = float.IsFinite(sample) ? sample : 0;
            a += x - first[index]; first[index] = x;
            b += a - second[index]; second[index] = a;
            c += b - third[index]; third[index] = b;
            if (++index == stride)
            {
                index = 0;
                ring[end++ & Mask] = c / (stride * stride * stride);
            }
        }
        Volatile.Write(ref publishedFrames, frames + input.Length);
    }

    public void Measure(BassTuning tuning, double concertA, Span<Pitch> result) =>
        Measure(tuning.Notes, concertA, result);

    public void Measure(ReadOnlySpan<int> notes, double concertA, Span<Pitch> result)
    {
        // No fixed targets requests one chromatic reading.
        if (result.Length < Math.Max(1, notes.Length)) throw new ArgumentException(Locale.Get("dsp.pitchCount"));
        result.Clear();
        // Align to the source clock before decimation. At 44.1 kHz a 100 ms
        // window spans 4410 input frames, which isn't a multiple of stride.
        int generation = Volatile.Read(ref capture);
        long completed = Volatile.Read(ref publishedFrames) * MeasurementsPerSecond / sampleRate;
        long end = completed * sampleRate / (MeasurementsPerSecond * stride);
        if (end < recent.Length) return;
        for (int i = 0; i < history.Length; i++)
            history[i] = ring[(end - history.Length + i) & Mask];
        // Discard a snapshot if the producer wrapped during the copy.
        if ((ulong)(Volatile.Read(ref publishedFrames) / stride - end) > (ulong)(Size - history.Length)) return;

        if (generation != Volatile.Read(ref capture)) return;
        BeginTracking(completed, generation);

        // Test the latest pluck first. Older strings in the long analysis
        // window should not keep lighting rows after the player moves on.
        if (TrySingleNote(notes, concertA, result) || notes.IsEmpty || end < window.Length / 2) return;

        double floor = Spectrum(window, 210);
        // Resolve near-target notes (including missing fundamentals) before
        // letting an overtone claim a neighboring string as far out of tune.
        MeasureChord(notes, concertA, result, floor, .75);
        MeasureChord(notes, concertA, result, floor, 3);
        FilterStrings(result[..notes.Length]);
    }

    void MeasureChord(ReadOnlySpan<int> notes, double concertA, Span<Pitch> result, double floor, double semitones)
    {
        for (int i = 0; i < notes.Length; i++)
        {
            if (result[i].Detected && !Explained(result[i].Hertz, result[..i])) continue;
            result[i] = default;
            double target = BassTuning.Hz(notes[i], concertA);
            var (low, high) = StringBand(notes, i, target, semitones);
            double hz = FindPeak(low, high, floor, result[..i]);
            if (hz > 0) result[i] = new(hz, 1200 * Math.Log2(hz / target));
        }
        // A pickup can suppress the fundamental. Require BOTH second and
        // third partials to agree and be unclaimed by any stronger evidence.
        for (int i = 0; i < notes.Length; i++)
        {
            if (result[i].Detected) continue;
            double target = BassTuning.Hz(notes[i], concertA);
            var (low, high) = StringBand(notes, i, target, semitones);
            double second = FindPeak(2 * low, 2 * high, floor, result);
            if (second == 0) continue;
            double tolerance = Math.Pow(2, 6 / 1200.0);
            double third = FindPeak(1.5 * second / tolerance, 1.5 * second * tolerance, floor, result);
            if (third == 0) continue;
            double hz = (second / 2 + third / 3) / 2;
            result[i] = new(hz, 1200 * Math.Log2(hz / target));
        }
    }

    double Spectrum(double[] weights, double upperHz, double relativeFloor = .025)
    {
        int length = weights.Length;
        var samples = history.AsSpan(history.Length - length);
        double mean = 0;
        foreach (double x in samples) mean += x;
        mean /= length;
        for (int i = 0; i < length; i++) spectrum[i] = (samples[i] - mean) * weights[i];
        Array.Clear(spectrum, length, Size - length);
        fft.Transform(spectrum);

        // Use the median spectral floor to avoid reporting broadband noise.
        Span<double> noise = stackalloc double[512];
        double strongest = 0;
        for (int k = 0; k < amplitude.Length; k++)
        {
            double mag = spectrum[k].Magnitude;
            amplitude[k] = mag;
            if (k % 8 == 0) noise[k / 8] = mag;
            if (k * hzPerBin >= 15 && k * hzPerBin <= upperHz) strongest = Math.Max(strongest, mag);
        }
        noise.Sort();
        return Math.Max(.00008 * .21 * length, Math.Max(strongest * relativeFloor, noise[256] * 7));
    }

    // In a strum, split adjacent strings halfway in pitch. Each peak
    // belongs to one row, even with closely spaced custom targets.
    static (double Low, double High) StringBand(ReadOnlySpan<int> notes, int i, double target, double semitones)
    {
        double below = i == 0 ? semitones : Math.Min(semitones, .5 * (notes[i] - notes[i - 1]));
        double above = i == notes.Length - 1 ? semitones : Math.Min(semitones, .5 * (notes[i + 1] - notes[i]));
        return (target * Math.Pow(2, -below / 12), target * Math.Pow(2, above / 12));
    }

    static bool Explained(double hz, ReadOnlySpan<Pitch> notes)
    {
        foreach (var note in notes)
        {
            if (!note.Detected) continue;
            double harmonic = Math.Round(hz / note.Hertz);
            if (harmonic >= 1 && Math.Abs(hz - harmonic * note.Hertz) < Math.Max(.65, .008 * hz)) return true;
        }
        return false;
    }

    double FindPeak(double lower, double upper, double floor, ReadOnlySpan<Pitch> claimed)
    {
        int low = Math.Max(1, (int)(lower / hzPerBin));
        int high = Math.Min(amplitude.Length - 2, (int)Math.Ceiling(upper / hzPerBin));
        double hz = 0;
        for (int k = low; k <= high; k++)
        {
            double l = amplitude[k - 1], m = amplitude[k], r = amplitude[k + 1];
            if (m < floor || m <= l || m < r) continue;
            double peak = PeakFrequency(k);
            // Skip overtones during the search so a quieter string can still win.
            if (peak < lower || peak >= upper || Explained(peak, claimed)) continue;
            hz = peak;
            floor = m;
        }
        return hz;
    }
}
