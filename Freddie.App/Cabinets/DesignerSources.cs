using Freddie.Audio;
using Freddie.Dsp;

namespace Freddie.App;

sealed class DesignerSources : ICabinetSources
{
    // The public distribution uses the CC BY modeled set. A local install
    // with the prepared Science library can still use its measured positions.
    static readonly string Science = Path.Combine(BundledCabinets.Bass, "Science");
    public static readonly bool HasScience = File.Exists(Path.Combine(Science, "6x10 SC10", "MD421", "6x10 SC10 - MD421 0 in.wav"));
    public bool HasMeasurements => HasScience;

    public float[] Speaker(SpeakerBox box, Microphone mic, int? inches, int rate)
    {
        if (HasScience && box is SpeakerBox.SC10 or SpeakerBox.Kappalite or SpeakerBox.Faital)
        {
            string name = box switch
            {
                SpeakerBox.SC10 => "6x10 SC10",
                SpeakerBox.Kappalite => "2x15 3015",
                _ => "2x15 15PR400"
            };
            string position = inches == null ? "Port" : $"{inches} in";
            return Impulses.Load(Path.Combine(Science, name, mic.ToString(), $"{name} - {mic} {position}.wav"), rate);
        }

        var (size, style) = box switch
        {
            SpeakerBox.SC10 => ("6x10", "Closed"),
            SpeakerBox.Kappalite => ("2x15", "Ported"),
            SpeakerBox.Faital => ("2x15", "Ported Horn"),
            SpeakerBox.Classic810 => ("8x10", "Closed"),
            SpeakerBox.Punch410 => ("4x10", "Ported"),
            SpeakerBox.Deep115 => ("1x15", "Ported"),
            _ => throw new ArgumentOutOfRangeException(nameof(box))
        };
        return Impulses.Load(Path.Combine(BundledCabinets.Bass, "Darwin's Cat - Modeled", "Typical",
            size, $"{size} - {style}.wav"), rate);
    }

    public float[] Room(StudioWall wall, int rate) =>
        Impulses.Load(Path.Combine(AppContext.BaseDirectory, "DesignerRooms", $"{wall}.wav"), rate);

    public static float[] Load(Settings sound, string? ir, int rate) => sound.Designer.Enabled
        ? new CabinetDesigner(new DesignerSources(), rate).Render(sound.Designer)
        : ir == null ? Impulses.Studio(rate) : Impulses.Load(ir, rate);
}
