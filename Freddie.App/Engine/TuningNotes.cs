using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// The worker needs pitches only. A zero-filled packet means the tuner is off.
// Keep the packet unmanaged so it can travel with the rest of Controls.
readonly record struct TuningNotes(int A, int B, int C, int D, int E, int F)
{
    public const int Capacity = 6;
    // Chromatic listens with no fixed string targets. Zero stays reserved for off.
    public static readonly TuningNotes Chromatic = new(-1, 0, 0, 0, 0, 0);
    public int Count => A <= 0 ? 0 : E == 0 ? 4 : F == 0 ? 5 : Capacity;
    public static TuningNotes From(BassTuning tuning)
    {
        if (tuning == BassTuning.Chromatic) return Chromatic;
        var n = tuning.Notes;
        return new(n[0], n[1], n[2], n[3], n.Length > 4 ? n[4] : 0, n.Length > 5 ? n[5] : 0);
    }

    public void CopyTo(Span<int> notes)
    {
        notes[0] = A; notes[1] = B; notes[2] = C;
        notes[3] = D; notes[4] = E; notes[5] = F;
    }

    public static HashSet<string> FactoryNames() =>
        BassTuning.Tunings.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static string? Error(BassTuning? draft, HashSet<string> takenNames)
    {
        if (draft == null || string.IsNullOrWhiteSpace(draft.Name) || draft.Name.Length > 32 || draft.Name != draft.Name.Trim())
            return Locale.Get("tuning.invalidName");
        if (takenNames.Contains(draft.Name))
            return Locale.Get("tuning.duplicateName");
        if (draft.Notes is not { Length: >= 4 and <= 6 }) return Locale.Get("tuning.invalidCount");
        var packet = From(draft);
        if (!packet.Valid || packet.Count != draft.Notes.Length) return Locale.Get("tuning.invalidNotes");
        return null;
    }

    public bool Valid => this == default || this == Chromatic || (A >= BassTuning.Lowest && A < B && B < C && C < D &&
        (E == 0 ? F == 0 : D < E && (F == 0 || E < F)) && Math.Max(D, Math.Max(E, F)) <= BassTuning.Highest);
}
