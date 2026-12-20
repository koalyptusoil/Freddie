using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed class DrivePedal : PedalDefinition
{
    public DrivePedal() : base(PedalSlot.Drive, "drive", Locale.Get("pedal.drive"),
        new(0xFFB782, 0xCE4F22, 0x882015, Lamp: 0xFF512D),
    [
        new Dial(nameof(Settings.Dirt), Locale.Get("dial.drive"), 0, 42, s => s.Dirt, (s, v) => s with { Dirt = v }),
        new Dial(nameof(Settings.Tone), Locale.Get("dial.tone"), 300, 16000, s => s.Tone, (s, v) => s with { Tone = v }, "Hz", true),
        new Dial(nameof(Settings.Blend), Locale.Get("dial.blend"), 0, 1, s => s.Blend, (s, v) => s with { Blend = v }, "%")
    ]) { }

    public override bool Enabled(Settings s) => s.Drive;
    public override Settings Toggle(Settings s) => s with { Drive = !s.Drive };
    public override string SwitchHint(Settings s) => Enabled(s) ? Locale.Get("hint.bypassDrive") : Locale.Get("hint.enableDrive");
    public override string SettingsHint => Locale.Get("hint.drive");
    public override void Wordmark(PanelArt art) => art.DriveWordmark();
    public override void Decal(PanelArt art, int x) => art.DriveDecal(x);
}

sealed partial class PanelArt
{
    internal void DriveWordmark()
    {
        c.RotateDegrees(-7);
        for (int i = 0; i < 3; i++) Line(-58, -8 + i * 6, -51 - i * 2, -8 + i * 6, Ivory, 2.6f);
        Text(Locale.Get("pedal.driveTitle"), 6, 2, 35, 0x772210, face: racing, fit: 116);
        Text(Locale.Get("pedal.driveTitle"), 5, 0, 35, Ivory, face: racing, fit: 116);
    }

    internal void DriveDecal(int x)
    {
        foreach (int sign in new[] { -1, 1 })
        {
            c.Save(); c.Translate(x, 535); c.Scale(sign, 1);
            Icon("M 24 6 L 52 -8 L 50 -2 L 80 -10 L 43 7 L 46 1 Z", 0, 0, Ivory, 2.3f);
            c.Restore();
        }
    }
}
