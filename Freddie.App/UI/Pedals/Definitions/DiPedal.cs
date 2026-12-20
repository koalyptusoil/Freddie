using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

abstract class DiPedal(DiModel model, string name, PedalFinish finish, Dial[] controls)
    : PedalDefinition(PedalSlot.Di, "stomp", name, finish, controls)
{
    public DiModel Model => model;
    public override int Width => 414;
    public override bool Enabled(Settings s) => s.Bdi;
    public override Settings Toggle(Settings s) => s with { Bdi = !s.Bdi };
    public override string SwitchHint(Settings s) => Enabled(s)
        ? Locale.Format("hint.bypassDi", Name) : Locale.Format("hint.enableDi", Name);
    public override string? SettingsHint => null;
    public virtual DiChoice[] Choices => [];
    public abstract void DrawModel(PanelArt art, PedalUnit unit);
    public override void Decal(PanelArt art, int x) => art.DiDecal(x, Finish.Light);
}

sealed partial class PanelArt
{
    internal void DiDecal(int x, int light)
    {
        foreach (int sign in new[] { -1, 1 })
        {
            int edge = x + sign * 179;
            Line(edge, 535, x + sign * 26, 535, light, 1.4f);
            Line(edge, 540, x + sign * 32, 540, light, 1.4f);
        }
    }

    void DrawDiPanel(Display d, PedalUnit unit, DiPedal pedal)
    {
        int x = unit.X, y = DiChoice.Model.Y;
        bool hot = d.Hot == DiChoice.Model.Key;
        Gradient(x - 186, y - 17, 372, 34, 4, 0x070A0C, 0x111616, unit.Light);
        Gradient(x - 185, y - 16, 370, 31, 3, 0x32383D, 0x161A1C, 0x111416);
        Screw(x - 171, y, 4);
        Keycap(x + 146, y - 12, 32, 25, hot);
        Icon("M -5 -2 L 0 3 L 5 -2", x + 162, y - 1, hot ? Gold : Ivory);
        pedal.DrawModel(this, unit);
        foreach (var choice in pedal.Choices)
        {
            int center = x + choice.Offset, w = choice.Width, top = choice.Y;
            if (top < 400) Text(choice.Caption, center, top - 23, 13, Ivory, face: legend, fit: 96);
            Keycap(center - w / 2, top - 13, w, 28, d.Hot == choice.Key);
            Text(choice.Label(d.Sound), center - 6, top - 2, 14, unit.Light, face: legend, fit: choice.Width - 16);
            Icon("M -3 -1 L 0 2 L 3 -1", center + w / 2 - 10, top - 1, Ivory, 1.5f);
        }
    }
}
