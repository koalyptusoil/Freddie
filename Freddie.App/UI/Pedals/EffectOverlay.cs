using Avalonia;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

// Shared layout and hit regions in the same logical coordinates as the rack.
// Existing dials keep their parameter bindings, range and value formatter.
sealed class EffectOverlay
{
    public PedalDefinition Pedal { get; }
    public readonly Dial[] Dials;
    public readonly int Left, Top, Width, Height;
    public int Right => Left + Width;
    readonly Hit power, close;
    public string Effect => power.Key;
    public bool Meter => Pedal.ReductionMeter;

    public EffectOverlay(PedalDefinition pedal)
    {
        Pedal = pedal;
        var controls = pedal.Controls;
        Width = 140 * controls.Length + 40;
        Height = Meter ? 352 : 254;
        Left = (PanelArt.W - Width) / 2;
        Top = (PanelArt.H - Height) / 2;
        power = new(pedal.Key, Right - 183, Top + 12, 113, 40);
        close = new("overlay-close", Right - 56, Top + 12, 40, 40);
        Dials = controls.Select((dial, i) => dial.At(Left + 90 + 140 * i, Top + Height - 119, 37, pedal.Enabled)).ToArray();
    }

    public string? KeyAt(Point p)
    {
        if (power.Contains(p.X, p.Y)) return power.Key;
        if (close.Contains(p.X, p.Y) || p.X < Left || p.X >= Right || p.Y < Top || p.Y >= Top + Height)
            return close.Key;
        return null;
    }
}

sealed partial class PanelArt
{
    void GearButton(int x, int y, bool hot)
    {
        Ball(x, y + 2, 17, 0x121313, 150);
        Chrome(x, y, 16, 0x131519, 0x36373B, 0xCBCCC8);
        Ball(x, y, 15, 0x0A0A0B);
        Chrome(x, y - 1, 13.3f, 0x747574, 0x2D3031, 0x18191A);
        Chrome(x, y - 1, 12, 0x35393A, 0x191B1C);
        int ink = hot ? Warm : Print;
        y--;
        c.Save();
        c.Translate(x, y);
        for (int i = 0; i < 8; i++)
        {
            Line(0, -6.8f, 0, -8.4f, ink, 2.6f);
            c.RotateDegrees(45);
        }
        Ball(0, 0, 7.2f, ink);
        Ball(0, 0, 5.3f, 0x1F2123);
        Arc(0, 0, 2.4f, 0, 360, ink, 1.5f);
        c.Restore();
    }

    SKBitmap EffectPlate(EffectOverlay panel) => Stamp(panel.Width + 40, panel.Height + 50, () =>
    {
        int x = 20, y = 20, w = panel.Width, h = panel.Height, right = x + w;
        Shadow(x + 2, y + 10, w, h, 16, 8, 225);
        Enclosure(panel.Pedal, x, y, w, h);
        Wordmark(panel.Pedal, x + 96, y + 32);
        Line(x + 19, y + 63, right - 19, y + 63, 0, 1, 155);
        Line(x + 19, y + 64, right - 19, y + 64, panel.Pedal.Finish.Light, 1, 156);
        Screw(x + 22, y + h - 34, 5); Screw(right - 22, y + h - 34, 5);
        if (panel.Meter)
        {
            Readout(x + 24, y + 82, w - 48, 78, 7);
            Text(Locale.Get("pedal.gainReduction"), x + 44, y + 105, 14, Print, align: SKTextAlign.Left, face: legend, fit: 124);
            Line(x + 175, y + 99, x + 175, y + 143, Edge);
            for (int db = 0; db <= 24; db += 3)
            {
                int tick = right - 54 - 20 * db;
                Line(tick, y + 122, tick, y + 125, 0x696C72);
                Text(db == 0 ? "0" : Locale.Format("pedal.negative", db), tick, y + 137, 12, Print, face: digital);
            }
        }
        foreach (var dial in panel.Dials)
        {
            int cx = dial.X - panel.Left + x, cy = dial.Y - panel.Top + y;
            ScaleTicks(cx, cy, 44, 6, Ivory);
            Readout(cx - 51, cy + 67, 102, 31);
        }
    });

    void DrawEffectOverlay(Display d, EffectOverlay panel)
    {
        int x = panel.Left, y = panel.Top, right = panel.Right;
        bool on = panel.Pedal.Enabled(d.Sound);
        Box(0, 0, W, H, 0, 0x030304, 184);
        if (!plates.TryGetValue(panel, out var plate)) plates[panel] = plate = EffectPlate(panel);
        c.DrawBitmap(plate, x - 20, y - 20);
        Toggle(right - 178, y + 32, on ? Locale.Get("pedal.active") : Locale.Get("pedal.bypass"), on, d.Hot == panel.Effect, labelWidth: 68);
        Keycap(right - 53, y + 15, 34, 35, d.Hot == "overlay-close");
        Icon("M -5 -5 L 5 5 M 5 -5 L -5 5", right - 36, y + 31, Print, 1.8f);
        if (panel.Meter)
        {
            Text(ReductionText(d), x + 44, y + 134, 22, on ? Gold : Dim, align: SKTextAlign.Left, face: digital);
            ReductionBar(d, right - 54, y + 103, 60, 8, 15);
        }
        foreach (var dial in panel.Dials)
        {
            int accent = RackKnob(dial, d);
            Text(dial.Label, dial.X, dial.Y + 55, 15, Ivory, face: legend, fit: 126);
            Text(dial.Text(d.Sound), dial.X, dial.Y + 82, 17, accent, face: digital);
        }
    }
}
