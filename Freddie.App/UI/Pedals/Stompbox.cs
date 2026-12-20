using Freddie.Dsp;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    readonly Dictionary<DiModel, (PedalLayout Layout, SKBitmap Plate)> boards = new();

    void BeginBoard(PedalLayout board)
    {
        c.Save();
        if (board.Scale == 1) return;
        c.Translate(0, PedalLayout.CenterY);
        c.Scale((float)board.Scale);
        c.Translate(0, -PedalLayout.CenterY);
    }

    const int Ivory = 0xF5EFDA;

    void DrawBoard(DiModel model, PedalLayout layout)
    {
        var board = new SKBitmap(W, StageBottom - StageTop);
        boards.Add(model, (layout, board));
        using var canvas = new SKCanvas(board);
        c = canvas;
        c.Translate(0, -StageTop);
        Gradient(0, StageTop, W, board.Height, 0, 0x0A0A0B, 0x272526, 0x131415);
        // Woven backing, rubber strips and the two aluminium rails.
        for (int y = StageTop; y < StageBottom; y += 5)
        {
            Line(0, y, W, y, 0x060607, 2, 125);
            for (int x = y % 2 == 0 ? 0 : 3; x < W; x += 6)
                Line(x, y - 2, x + 2, y, 0xAEA59D, 1, 22);
        }
        Grain(0, StageTop, W, 581, 0, false, 149);
        BeginBoard(layout);
        int width = layout.Width;
        foreach (int y in new[] { 187, 685 })
        {
            Gradient(0, y, width, 22, 0, 0x474747, 0x222324, 0x0E0F10, 0x080809);
            Line(0, y + 1, width, y + 1, 0x545452);
            Line(0, y + 18, width, y + 18, 0x343435);
            Grain(0, y, width, 22, 0, true, 150);
            foreach (int x in new[] { 20, width - 20 }) Screw(x, y + 10, 5);
        }
        Text(Locale.Get("amp.input"), 47, 197, 13, Print, align: SKTextAlign.Left, face: legend);
        Text(Locale.Get("amp.amp"), width - 47, 197, 13, Print, align: SKTextAlign.Right, face: legend);
        Line(92, 197, width - 92, 197, 0x8B8B84, 1);
        foreach (var unit in layout.Units)
        {
            int x = unit.X, w = unit.Width, left = x - w / 2;
            Ball(x, 197, 5, 0x070808);
            Ball(x, 197, 3.5f, unit.Light);
            if (left != PedalLayout.Margin) Icon("M -4 -4 L 2 0 L -4 4", left - PedalLayout.Gap / 2, 197, Print, 2);
            Shadow(left + 6, 258, w + 3, 410, 20, 11, 246);
            Shadow(left + 3, 246, w, 422, 17, 4);
        }
        for (int i = 0; i <= layout.Units.Length; i++)
        {
            int joint = i == layout.Units.Length ? width - PedalLayout.Margin + PedalLayout.Gap / 2
                : layout.Units[i].X - layout.Units[i].Width / 2 - PedalLayout.Gap / 2;
            Gradient(joint - 24, 447, 48, 26, 3, 0x252524, 0x616262, 0x191A1A, 0x040404);
            foreach (int x in new[] { joint - 16, joint + 5 })
            {
                Gradient(x, 441, 11, 38, 2, 0x373430, 0xF2EFE7, 0x7C7D7C, 0x343030, 0xAAABA7, 0x090909);
                for (int j = 1; j <= 10; j += 3) Line(x + j, 443, x + j, 478, 0, 1, 130);
            }
        }
        foreach (var unit in layout.Units)
        {
            int x = unit.X, w = unit.Width, left = x - w / 2;
            bool brushed = unit.Pedal.Finish.Brushed;
            Enclosure(unit.Pedal, left, 234, w, 424);
            if (unit.HasGear) Wordmark(unit.Pedal, x - 17, 270);
            unit.Pedal.Decal(this, x);
            foreach (var dial in unit.Knobs)
            {
                int r = dial.Radius + (unit.HasGear ? 8 : 6);
                ScaleTicks(dial.X, dial.Y, r, unit.HasGear ? 8 : 6, brushed ? unit.Light : Ivory);
            }
            Screw(left + 20, 627, 5);
            Screw(left + w - 20, 627, 5);
            if (unit.HasGear) Readout(x - 46, 448, 92, 30);
            if (unit.Pedal.ReductionMeter) Readout(x - 87, 485, 174, 27);
        }
        c.Restore();
        board.SetImmutable();
    }

    void Enclosure(PedalDefinition pedal, int left, int top, int w, int h)
    {
        int r = pedal.SettingsHint != null ? 16 : 11;
        var (light, paint, shadow, _, brushed) = pedal.Finish;
        Gradient(left, top, w, h, r, paint, shadow, 0x141415);
        Box(left, top + 4, w, h - 7, r, shadow, 101);
        Outline(left, top + 2, w, h - 7, r, 0x0F1010, 1.5f);
        Gradient(left, top, w, h - 10, r, light, paint, shadow, shadow);
        Box(left + 1, top + 1, w - 2, h - 12, r - 1, 0x191512, 88);
        Gradient(left + 2, top + 2, w - 4, h - 15, r - 1, paint, paint, shadow);
        using var sheen = SKShader.CreateLinearGradient(new(left + w * .28f, top), new(left + w * .72f, top + h),
            [Color(paint), Color(paint), Color(shadow)], [0, .22f, 1], SKShaderTileMode.Clamp);
        Fill(White); p.Shader = sheen;
        c.DrawRoundRect(SKRect.Create(left + 4, top + 4, w - 8, h - 21), r - 3, r - 3, p);
        Grain(left + 2, top + 2, w - 4, h - 15, r - 1, brushed, brushed ? (byte)205 : (byte)166);
        Line(left + 3, top + r, left + 3, top + h - 15 - r, light, 1.3f, 73);
        Line(left + r, top + 1, left + w - r, top + 1, 0xFFFFF6, 1, 142);
        Line(left + 1, top + r, left + 1, top + h - 11 - r, 0xFFFFFF, 1, 50);
        Line(left + w - 2, top + r, left + w - 2, top + h - 11 - r, 0x030304, 1.6f, 116);
    }

    internal void PrintPedalName(string name) => Text(name, 0, 0, 22, Ivory, face: legend, fit: 142);

    void Wordmark(PedalDefinition pedal, int x, int y)
    {
        c.Save();
        c.Translate(x, y);
        pedal.Wordmark(this);
        c.Restore();
    }

    void PedalPanel(Display d)
    {
        var (layout, plate) = boards[d.Sound.Di];
        c.DrawBitmap(plate, 0, StageTop);
        BeginBoard(layout);
        foreach (var unit in layout.Units)
        {
            int x = unit.X;
            if (unit.HasGear) GearButton(unit.GearX, 272, d.Hot == unit.GearKey);
            else if (unit.Pedal is DiPedal di) DrawDiPanel(d, unit, di);
            foreach (var dial in unit.Knobs)
            {
                bool hover = d.Hover == dial;
                Rotary(dial.X, dial.Y, dial.Radius, (float)dial.Position(d.Sound), hover);
                Text(dial.Label, dial.X, dial.Y + dial.Radius + (unit.HasGear ? 15 : 13), 14, Ivory, face: legend, fit: 90);
                if (unit.HasGear) Text(dial.Text(d.Sound), x, 463, 18, hover ? Gold : Phosphor, face: digital);
                else if (hover)
                {
                    Readout(dial.X - 33, dial.Y - 13, 66, 26);
                    Text(dial.Text(d.Sound), dial.X, dial.Y, 15, Gold, face: digital);
                }
            }
            if (unit.Pedal.ReductionMeter) PedalMeter(d, x);
            bool on = unit.Pedal.Enabled(d.Sound);
            Jewel(x, 535, 8, on, unit.Pedal.Finish.Lamp);
            c.DrawBitmap(foot, SKRect.Create(x - 56, 594 - 56, 112, 112), sampling);
            if (d.Hot == unit.Pedal.Key) Arc(x, 594, 40, 0, 359, Gold, 1.6f);
        }
        c.Restore();
    }
}
