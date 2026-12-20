namespace Freddie.Dsp;

public sealed record BassTuning(string Name, params int[] Notes)
{
    public const int Lowest = 12, Highest = 55; // C0 through G3
    // Chromatic has no fixed targets. Keep it outside the indexed list so
    // existing saved tunings retain their original string order and IDs.
    public static BassTuning Chromatic { get; } = new("Chromatic");
    public static int NearestNote(double hz, double concertA) =>
        (int)Math.Round(69 + 12 * Math.Log2(hz / concertA));

    // MIDI pitches, low string first.
    public static readonly IReadOnlyList<BassTuning> Tunings =
    [
        new("4 · Standard",28,33,38,43),
        new("5 · Standard",23,28,33,38,43),
        new("6 · Standard",23,28,33,38,43,48),
        new("4 · Drop D",26,33,38,43),
        new("4 · Half step down",27,32,37,42),
        new("4 · Whole step down",26,31,36,41),
        new("5 · Drop A",21,28,33,38,43)
    ];

    public static double Hz(int note, double concertA = 440) => concertA * Math.Pow(2, (note - 69) / 12.0);
    static readonly string[] Names = ["C", "C#", "D", "Eb", "E", "F", "Gb", "G", "Ab", "A", "Bb", "B"];
    public static string NoteName(int note) => Names[note % 12] + (note / 12 - 1);
}

public readonly record struct Pitch(double Hertz, double Cents)
{
    public const double ToleranceCents = 10;
    public bool Detected => Hertz > 0;
    public bool InTune => Detected && Math.Abs(Cents) <= ToleranceCents;
}
