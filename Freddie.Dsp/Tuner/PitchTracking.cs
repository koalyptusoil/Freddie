namespace Freddie.Dsp;

public sealed partial class PolyphonicTuner
{
    // The consumer alone owns tracking. Repeated polls of a completed window
    // use the same prior state. A producer reset invalidates both snapshots.
    readonly record struct Tracking(double Hz, double Envelope, double Second = 0, double Third = 0);
    Tracking prior, current;
    long lastWindow;
    int capture, lastCapture;

    void BeginTracking(long completed, int generation)
    {
        if (generation != lastCapture || completed < lastWindow)
        {
            prior = current = default;
            lastCapture = generation;
        }
        else if (completed != lastWindow)
        {
            long elapsed = completed - lastWindow;
            prior = elapsed > 7 ? default : current with
            {
                Envelope = current.Envelope * Math.Pow(.72, elapsed),
                Hz = elapsed > 3 ? 0 : current.Hz
            };
        }
        lastWindow = completed;
        current = new(0, prior.Envelope);
    }

    bool Continuing(double hz) => prior.Hz > 0 && Math.Abs(hz - prior.Hz) < .045 * prior.Hz;

    // Normalize FFT amplitudes for the Blackman window. A quiet held note
    // can keep ringing below the level required to acquire a new one.
    bool Audible(double level, double hz)
    {
        bool held = Continuing(hz);
        double threshold = held ? .00010 : .00025;
        double relative = held ? .04 : .25;
        return level >= Math.Max(threshold, relative * prior.Envelope);
    }

    void Track(Tracking signal) =>
        current = signal with { Envelope = Math.Max(signal.Envelope, prior.Envelope) };

    Tracking SingleLevel(ReadOnlySpan<(double Hz, double Level)> peaks, double hz)
    {
        double power = 0, second = 0, third = 0;
        double scale = .21 * recent.Length;
        foreach (var peak in peaks)
        {
            int n = Harmonic(peak.Hz, hz);
            if (n == 0) continue;
            if (n == 2) second = peak.Level / scale;
            if (n == 3) third = peak.Level / scale;
            power += peak.Level * peak.Level;
        }
        double level = Math.Sqrt(power) / scale;
        // A ringing partial can outlast the fundamental. Only carry the
        // original pitch if that partial was present and has no new attack.
        if (prior.Hz > 0)
        {
            int n = Harmonic(hz, prior.Hz);
            double before = n == 2 ? prior.Second : n == 3 ? prior.Third : 0;
            if (before > 0 && level <= 1.08 * before && Math.Abs(hz - n * prior.Hz) < .008 * hz)
                return new(hz / n, level, n == 2 ? level : 0, n == 3 ? level : 0);
        }
        return new(hz, level, second, third);
    }

    // When more than one string is ringing, compare the energy of each
    // harmonic series. A short increase in a competing peak should not
    // dislodge a note that still has substantial support.
    double ChooseVoice(ReadOnlySpan<(double Hz, double Level)> peaks, double strongest, double totalPower)
    {
        double best = 0, voice = 0;
        foreach (var candidate in peaks)
        {
            if (candidate.Hz > 550 || candidate.Level < strongest * .10) continue;
            double power = 0;
            foreach (var peak in peaks)
            {
                int n = Harmonic(peak.Hz, candidate.Hz);
                if (n is >= 1 and <= 12) power += peak.Level * peak.Level;
            }
            bool held = Continuing(candidate.Hz);
            // With no established pitch, prefer silence to an ambiguous tie.
            if (power < totalPower * (held ? .25 : .60)) continue;
            double score = power * (held ? 2.25 : 1);
            if (score <= best) continue;
            best = score;
            voice = candidate.Hz;
        }
        return voice;
    }

    static int Harmonic(double peak, double hz)
    {
        int n = (int)Math.Round(peak / hz);
        double tolerance = Math.Min(.22 * hz, Math.Max(1.1, .014 * peak));
        return Math.Abs(peak - n * hz) <= tolerance ? n : 0;
    }

    double StringLevel(double hz)
    {
        double scale = .21 * window.Length;
        double Level(int multiple)
        {
            int bin = (int)Math.Round(hz * multiple / hzPerBin);
            return bin < amplitude.Length ? amplitude[bin] / scale : 0;
        }
        // Count a missing fundamental only when both recovery peaks agree.
        return Math.Max(Level(1), Math.Min(Level(2), Level(3)));
    }

    void FilterStrings(Span<Pitch> pitches)
    {
        double strongest = 0;
        foreach (var pitch in pitches)
            if (pitch.Detected) strongest = Math.Max(strongest, StringLevel(pitch.Hertz));
        int count = 0;
        double hz = 0;
        for (int i = 0; i < pitches.Length; i++)
        {
            var pitch = pitches[i];
            if (!pitch.Detected) continue;
            double level = StringLevel(pitch.Hertz);
            if (level < .18 * strongest || !Audible(level, pitch.Hertz))
            {
                pitches[i] = default;
                continue;
            }
            count++;
            hz = pitch.Hertz;
        }
        if (count != 0) Track(new(count == 1 ? hz : 0, strongest));
    }
}
