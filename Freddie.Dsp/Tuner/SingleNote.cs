namespace Freddie.Dsp;

public sealed partial class PolyphonicTuner
{
    // Fit the log spectrum at a local maximum for sub-bin resolution.
    double PeakFrequency(int k)
    {
        double u = Math.Log(amplitude[k - 1] / amplitude[k]);
        double v = Math.Log(amplitude[k + 1] / amplitude[k]);
        return (k + .5 * (u - v) / (u + v)) * hzPerBin;
    }

    // Return false only when the input needs the longer chord analysis.
    bool TrySingleNote(ReadOnlySpan<int> notes, double concertA, Span<Pitch> result)
    {
        Span<(double Hz, double Level)> buffer = stackalloc (double, double)[64];
        int count = ReadPeaks(recent, buffer, out var dominant);
        if (count < 0) return false;
        if (count == 0) return true; // Silence must not revive a previous chord.

        var peaks = buffer[..count];
        var (hz, inferred) = Fundamental(peaks, dominant);
        double totalPower = 0;
        foreach (var peak in peaks) totalPower += peak.Level * peak.Level;
        if (notes.IsEmpty && (hz == 0 || (prior.Hz > 0 && !Continuing(hz))))
        {
            double voice = ChooseVoice(peaks, dominant.Level, totalPower);
            if (voice > 0 && (hz == 0 || Continuing(voice))) hz = voice;
        }
        if (hz == 0) return false;

        // A mains peak can mask a quieter low string in the short window.
        // Check the longer history only if it has the same dominant partial.
        if (count > 1 && NearMains(peaks))
        {
            Span<(double Hz, double Level)> sustained = stackalloc (double, double)[64];
            int n = ReadPeaks(window, sustained, out var strong);
            if (n > 0 && Math.Abs(strong.Hz - dominant.Hz) < .6)
            {
                var stable = Fundamental(sustained[..n], strong);
                if (Math.Abs(stable.Hz - hz) < .025 * hz ||
                    (!stable.Inferred && Math.Abs(2 * stable.Hz - hz) < .01 * hz))
                    (hz, inferred) = stable;
            }
        }
        var signal = SingleLevel(peaks, hz);
        hz = signal.Hz;
        if (!Audible(signal.Envelope, hz)) return true;
        if (notes.IsEmpty)
        {
            Track(signal);
            double target = BassTuning.Hz(BassTuning.NearestNote(hz, concertA), concertA);
            result[0] = new(hz, 1200 * Math.Log2(hz / target));
            return true;
        }

        int nearest = -1;
        double cents = 0;
        for (int i = 0; i < notes.Length; i++)
        {
            double error = 1200 * Math.Log2(hz / BassTuning.Hz(notes[i], concertA));
            if (nearest >= 0 && Math.Abs(error) >= Math.Abs(cents)) continue;
            nearest = i;
            cents = error;
        }
        // Fourths and fifths can resemble a missing lower note. Check
        // whether the actual peaks fit two open strings more closely.
        if (inferred && Math.Abs(cents) > 75 && MatchesChord(peaks, notes, concertA)) return false;
        Track(signal);
        result[nearest] = new(hz, cents);
        return true;
    }

    static bool NearMains(ReadOnlySpan<(double Hz, double Level)> peaks)
    {
        foreach (var peak in peaks)
            if (Math.Abs(peak.Hz - 50) < 1.5 || Math.Abs(peak.Hz - 60) < 1.5) return true;
        return false;
    }

    int ReadPeaks(double[] weights, Span<(double Hz, double Level)> peaks, out (double Hz, double Level) dominant)
    {
        // Keep a quiet fundamental even when pickup cancellation puts it
        // well below the loudest overtone. The absolute and noise gates remain.
        double floor = Spectrum(weights, 960, .0075);
        int count = 0;
        dominant = default;
        for (int k = (int)(15 / hzPerBin); k * hzPerBin <= 960; k++)
        {
            double level = amplitude[k];
            if (level < floor || level <= amplitude[k - 1] || level < amplitude[k + 1]) continue;
            if (count == peaks.Length) return -1;
            peaks[count] = (PeakFrequency(k), level);
            if (level > dominant.Level) dominant = peaks[count];
            count++;
        }
        return count;
    }

    static bool MatchesChord(ReadOnlySpan<(double Hz, double Level)> peaks, ReadOnlySpan<int> notes, double concertA)
    {
        int matches = 0;
        foreach (int note in notes)
        {
            double target = BassTuning.Hz(note, concertA);
            foreach (var peak in peaks)
            {
                if (Math.Abs(1200 * Math.Log2(peak.Hz / target)) > 75) continue;
                if (++matches == 2) return true;
                break;
            }
        }
        return false;
    }

    // Compare possible harmonic series instead of accepting the loudest
    // peak as the note. Two pickups can attenuate different low partials.
    static (double Hz, bool Inferred) Fundamental(ReadOnlySpan<(double Hz, double Level)> peaks,
        (double Hz, double Level) dominant)
    {
        double best = 0;
        (double Hz, bool Inferred) result = default;
        for (int divisor = 1; divisor <= 12; divisor++)
        {
            double hz = dominant.Hz / divisor;
            if (hz < 15) break;
            if (hz > 550) continue;
            double support = 0, power = 0, residual = 0, estimate = 0, confidence = 0;
            int partials = 0;
            foreach (var peak in peaks)
            {
                // A quiet mains tone can otherwise create a false common
                // divisor. Keep it when it agrees with the predicted root.
                bool mains = Math.Abs(peak.Hz - 50) < .4 || Math.Abs(peak.Hz - 60) < .4;
                if (mains && peak.Level < .4 * dominant.Level && Math.Abs(peak.Hz - hz) > .4) continue;
                int n = Harmonic(peak.Hz, hz);
                if (n == 0)
                {
                    residual += peak.Level * peak.Level;
                    continue;
                }
                // A faint root can confirm the octave. Inferring a missing
                // root needs stronger evidence than attack sidelobes.
                if (n == 1 || (n <= 12 && peak.Level >= .08 * dominant.Level))
                    partials |= 1 << n;
                // Blend partials by power, discounting the stretch of higher
                // orders. Crossing amplitudes then move pitch continuously.
                double weight = peak.Level * peak.Level / (n * n * n);
                estimate += weight * peak.Hz / n;
                confidence += weight;
                support += peak.Level;
                power += peak.Level * peak.Level;
            }
            // Let a little stray energy (hum, attack, string noise) through,
            // but send distinct simultaneous notes to the chord detector.
            if (residual > .10 * power) continue;
            bool inferred = (partials & (1 << 1)) == 0;
            if (inferred)
            {
                // Even harmonics alone cannot prove a lower octave. Require
                // a pair of coprime partials, including a low one.
                if (!SupportsMissingRoot(partials)) continue;
                support -= .025 * dominant.Level;
            }
            if (support <= best) continue;
            best = support;
            result = (estimate / confidence, inferred);
        }
        return result;
    }

    static bool SupportsMissingRoot(int partials)
    {
        for (int i = 2; i <= 3; i++)
        {
            if ((partials & (1 << i)) == 0) continue;
            for (int j = i + 1; j <= 9; j++)
            {
                if ((partials & (1 << j)) == 0) continue;
                if (j % i != 0) return true;
            }
        }
        return false;
    }
}
