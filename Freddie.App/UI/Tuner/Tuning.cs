using Freddie.Dsp;

namespace Freddie.App;

sealed partial class AmpWindow
{
    volatile bool tunerMuted = true;
    int tuningIndex, concertA = 440;
    int selectedString = -1;
    int focusString;
    internal int FocusString => selectedString >= 0 ? selectedString : focusString;

    void FocusNote(int i)
    {
        selectedString = selectedString == i ? -1 : i;
        UpdateFocus();
    }

    void UpdateFocus()
    {
        if (selectedString >= 0) return;
        for (int i = 0; i < Targets.Notes.Length; i++)
        {
            if (!readings[i].Detected) continue;
            // Prefer the string that needs the most adjustment. Hysteresis
            // keeps two nearly identical errors from swapping every frame.
            if (!readings[focusString].Detected ||
                Math.Abs(readings[i].Cents) > Math.Abs(readings[focusString].Cents) + 1.5)
                focusString = i;
        }
    }
    BassTuning[] customTunings = [];
    BassTuning? customTuning;
    bool chromatic = true;
    BassTuning FactoryTuning => chromatic ? BassTuning.Chromatic : BassTuning.Tunings[tuningIndex];
    internal BassTuning Targets => customTuning ?? FactoryTuning;

    readonly Pitch[] readings = new Pitch[TuningNotes.Capacity];
    readonly PitchSmoother[] smoothers = new PitchSmoother[TuningNotes.Capacity];
    internal ReadOnlySpan<Pitch> TunerReadings => readings;

    void ClearReadings()
    {
        Array.Clear(readings);
        Array.Clear(smoothers);
    }

    void SetReference(int hz)
    {
        int next = Math.Clamp(hz, 430, 450);
        if (next != concertA) ClearReadings();
        concertA = next;
    }

    void RefreshTuner()
    {
        ClearReadings();
        selectedString = -1; focusString = 0;
    }

    void SelectTuning(BassTuning target)
    {
        if (target != Targets) RefreshTuner();
        customTuning = null;
        if (target == BassTuning.Chromatic) chromatic = true;
        else
        {
            customTuning = target;
            for (int i = 0; i < BassTuning.Tunings.Count; i++)
            {
                if (target != BassTuning.Tunings[i]) continue;
                chromatic = false;
                tuningIndex = i;
                customTuning = null;
                break;
            }
        }
        Draw();
    }

    void ReadPitches(ReadOnlySpan<Pitch> frame)
    {
        if (Targets == BassTuning.Chromatic)
        {
            readings[0] = smoothers[0].Chromatic(frame[0], concertA);
            return;
        }
        int active = 0, source = -1;
        for (int i = 0; i < frame.Length; i++)
            if (frame[i].Detected) { active++; source = i; }

        if (active == 1)
        {
            var pitch = frame[source];
            int target = selectedString >= 0 ? selectedString : source;
            // Keep the previous row through small fluctuations halfway between
            // strings. A manual pin locks the target for an isolated pluck.
            if (selectedString < 0 && source != focusString && readings[focusString].Detected)
            {
                double oldError = CentsFrom(pitch.Hertz, focusString);
                if (Math.Abs(oldError) < Math.Abs(pitch.Cents) + 20) target = focusString;
            }
            if (target != source) pitch = new(pitch.Hertz, CentsFrom(pitch.Hertz, target));
            for (int i = 0; i < frame.Length; i++)
            {
                if (i != target) smoothers[i] = default;
                readings[i] = i == target ? smoothers[i].Update(pitch) : default;
            }
        }
        else
        {
            for (int i = 0; i < frame.Length; i++)
                readings[i] = smoothers[i].Update(frame[i]);
        }
        UpdateFocus();
    }

    double CentsFrom(double hz, int index) =>
        1200 * Math.Log2(hz / BassTuning.Hz(Targets.Notes[index], concertA));
}

// One filter per string, updated once per 100 ms measurement.
struct PitchSmoother
{
    Pitch older, previous, shown;
    int misses, pendingNote;

    public Pitch Chromatic(Pitch sample, int reference)
    {
        // Never average cents across different note names. Require a second
        // reading before changing labels near a semitone boundary.
        if (sample.Detected && shown.Detected)
        {
            int next = BassTuning.NearestNote(sample.Hertz, reference);
            if (next != BassTuning.NearestNote(shown.Hertz, reference))
            {
                if (pendingNote != next) { pendingNote = next; return shown; }
                this = default;
            }
        }
        pendingNote = 0;
        return Update(sample);
    }

    public Pitch Update(Pitch sample)
    {
        if (!sample.Detected)
        {
            if (shown.Detected && ++misses > 2) this = default;
            return shown;
        }
        misses = 0;
        if (!shown.Detected) return shown = previous = older = sample;

        // A median of three rejects isolated jumps before smoothing the motion.
        var (low, high) = older.Cents < previous.Cents ? (older, previous) : (previous, older);
        var median = sample.Cents < low.Cents ? low : sample.Cents > high.Cents ? high : sample;
        older = previous;
        previous = sample;

        // Ignore sub-cent wobble without sticking on the wrong side of ±10.
        double distance = Math.Abs(median.Cents - shown.Cents);
        if (distance < .5 && median.InTune == shown.InTune) return shown;
        // Follow deliberate turns faster than small pitch fluctuations.
        double weight = Math.Clamp(distance / 16, .25, .5);
        shown = distance < .5 ? median :
            new(shown.Hertz + weight * (median.Hertz - shown.Hertz),
                shown.Cents + weight * (median.Cents - shown.Cents));
        return shown;
    }
}

record TunerView(BassTuning Tuning, int Reference, bool Muted, Pitch[] Notes, int Focus, bool Pinned);
