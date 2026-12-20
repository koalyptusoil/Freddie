using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed class BdiPedal : DiPedal
{
    public BdiPedal() : base(DiModel.Bdi21, Locale.Get("pedal.bdi"), new(0x97BFDA, 0x25668D, 0x102C43),
    [
        new Dial(nameof(Settings.BdiLevel), Locale.Get("dial.level"), 0, 1, s => s.BdiLevel, (s, v) => s with { BdiLevel = v }, "%"),
        new Dial(nameof(Settings.BdiTreble), Locale.Get("dial.treble"), 0, 1, s => s.BdiTreble, (s, v) => s with { BdiTreble = v }, "%"),
        new Dial(nameof(Settings.BdiBass), Locale.Get("dial.bass"), 0, 1, s => s.BdiBass, (s, v) => s with { BdiBass = v }, "%"),
        new Dial(nameof(Settings.BdiBlend), Locale.Get("dial.blend"), 0, 1, s => s.BdiBlend, (s, v) => s with { BdiBlend = v }, "%"),
        new Dial(nameof(Settings.BdiPresence), Locale.Get("dial.presence"), 0, 1, s => s.BdiPresence, (s, v) => s with { BdiPresence = v }, "%"),
        new Dial(nameof(Settings.BdiDrive), Locale.Get("dial.drive"), 0, 1, s => s.BdiDrive, (s, v) => s with { BdiDrive = v }, "%")
    ]) { }

    public override Dial[] Place(int x) =>
        Controls.Select((dial, i) => dial.At(x + (i % 3 - 1) * 130, 337 + i / 3 * 120, 33, Enabled)).ToArray();

    public override void DrawModel(PanelArt art, PedalUnit unit) => art.BdiLabel(unit);
}

sealed partial class PanelArt
{
    internal void BdiLabel(PedalUnit unit)
    {
        int x = unit.X, y = DiChoice.Model.Y;
        Text(Locale.Get("pedal.bdi"), x - 77, y - 1, 23, Ivory, face: wide);
        Line(x - 14, y - 10, x - 14, y + 9, unit.Light, 1.3f);
        Text(Locale.Get("pedal.bassDriver"), x + 60, y - 1, 16, unit.Light, face: legend, fit: 148);
    }
}
