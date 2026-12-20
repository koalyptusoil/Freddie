using Freddie.Dsp;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    SKBitmap? designerPlate;
    SpeakerBox drawnBox;

    void DesignerPanel(Display data)
    {
        var d = data.Sound.Design;
        if (designerPlate == null || drawnBox != d.Box)
        {
            designerPlate?.Dispose();
            drawnBox = d.Box;
            designerPlate = Stamp(W, StageBottom - StageTop, () =>
            {
                c.Translate(0, -StageTop);
                Fascia(0, StageTop, W, StageBottom - StageTop);
                foreach (int x in new[] { 16, 1184 })
                    foreach (int y in new[] { 176, 719 }) Screw(x, y, 6);
                Text(Locale.Get("designer.name"), 199, 203, 28, 0x131415, align: SKTextAlign.Left, face: wide, fit: 400);
                Text(Locale.Get("designer.name"), 199, 201, 28, Ivory, align: SKTextAlign.Left, face: wide, fit: 400);
                Box(40, 236, 521, 474, 9, 0x727476);
                Gradient(40, 235, 521, 474, 9, 0x070809, 0x17191B, 0x0B0C0E);
                Falloff(300, 480, 242, 0xB9C2CD, 71);
                SpeakerArt(d.Box);
                OverheadScene(new CabinetTopView(d.Box));
                Line(584, 248, 584, 699, 0x151617);
                Line(585, 248, 585, 699, 0x595C5C);
            });
        }
        c.DrawBitmap(designerPlate, 0, StageTop);
        Keycap(42, 181, 119, 43, data.Hot == "amp-back");
        Icon("M 4 -6 L -2 0 L 4 6", 63, 201, Print);
        Text(Locale.Get("amp.amp"), 108, 201, 18, Print, face: legend, fit: 77);
        Keycap(782, 181, 131, 43, data.Hot == "ir-mode");
        Text(Locale.Get("designer.loader"), 847, 201, 17, Print, face: legend, fit: 115);
        Toggle(948, 202, Locale.Get("cabinet.title"), data.Sound.Cab, data.Hot == "cab", 16, 85);
        GearButton(1115, 202, data.Advanced || data.Hot == "advanced");
        Selector(117, 365, DesignerLayout.BoxName(d.Box), "box-model", data, data.Building ? Warm : Phosphor);
        for (int i = 0; i < 2; i++)
        {
            int x = 624 + 274 * i;
            bool b = i == 1, edit = b == data.MicB;
            int ink = b ? Warm : Phosphor;
            Keycap(x, 254, 49, 43, data.Hot == (b ? "mic-b" : "mic-a"), edit);
            Text(b ? Locale.Get("designer.b") : Locale.Get("designer.a"), x + 24, 274, 20,
                edit ? ink : Dim, face: wide);
            Selector(x + 56, 183, b && !d.Dual ? Locale.Get("designer.add") :
                DesignerLayout.MicName(b ? d.B.Mic : d.A.Mic), b ? "model-b" : "model-a", data,
                b && !d.Dual ? Dim : ink);
        }
        if (data.Advanced)
        {
            Fascia(605, 306, 550, 410, 9);
            DesignerControls(data);
        }
        else MicPlacementPanel(data);
    }

    void Selector(int x, int w, string label, string key, Display data, int tint)
    {
        Readout(x, 254, w, 43);
        if (data.Hot == key) Outline(x, 254, w, 43, 4, Warm, 1);
        Text(label, x + w / 2 - 7, 275, 19, tint, face: digital, fit: w - 48);
        Icon("M -4 -2 L 0 2 L 4 -2", x + w - 20, 276, tint);
    }

    void DesignerControls(Display data)
    {
        var design = data.Sound.Design;
        foreach (var dial in DesignerLayout.Dials(data.MicB))
        {
            bool enabled = dial.Enabled(data.Sound);
            int color = enabled ? Print : Dim;
            ScaleTicks(dial.X, dial.Y, dial.Radius + 5, 5, color);
            int tint = RackKnob(dial, data);
            Text(dial.Label, dial.X, dial.Y - 56, 16, color, face: legend, fit: 120);
            Text(dial.Text(data.Sound), dial.X, dial.Y + 52, 16, tint, face: digital, fit: 120);
        }
        Toggle(620, 662, Locale.Get("designer.dual"), design.Dual, data.Hot == "dual", 15, 73);
        Toggle(748, 662, Locale.Get("designer.align"), design.Align, data.Hot == "align", 15, 64);
        Toggle(867, 662, Locale.Get("designer.invert"), design.Invert, data.Hot == "invert", 15, 68);
        bool wood = design.Wall == StudioWall.Wood;
        Keycap(991, 640, 145, 44, data.Hot == "wall", wood);
        Text(wood ? Locale.Get("designer.wood") : Locale.Get("designer.felt"), 1064, 661, 16,
            wood ? Warm : Ivory, face: legend, fit: 130);
    }
}
