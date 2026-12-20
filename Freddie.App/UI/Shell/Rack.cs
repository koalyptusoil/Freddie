using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    void Fascia(int x, int y, int w, int h, int r = 0)
    {
        Gradient(x, y, w, h, r, 0x45484A, 0x353739, 0x303235, 0x242628);
        Grain(x, y, w, h, r);
        Line(x + r, y + 1, x + w - r, y + 1, 0x8A8A89, 1);
        Line(x + r, y + h - 2, x + w - r, y + h - 2, 0x101112, 3);
    }

    void Readout(float x, float y, float w, float h, float r = 4)
    {
        Gradient(x, y, w, h, r, 0x101113, 0x16171A, 0x717473);
        Box(x + 1, y + 1, w - 2, h - 2, r, 0x07090A);
        Gradient(x + 3, y + 3, w - 6, h - 6, r - 2, 0x090D0E, 0x142023, 0x0A1012);
        Box(x + 4, y + 4, w - 8, h * .36f, r - 2, 0xC7D9D6, 10);
    }

    void Keycap(int x, int y, int w, int h, bool hot = false, bool down = false, bool ivory = false)
    {
        var id = (w, h, down, ivory);
        if (!keys.TryGetValue(id, out var key)) keys[id] = key = MakeKey(w, h, down, ivory);
        c.DrawBitmap(key, x - 1, y - 1);
        if (hot) Outline(x, y, w, h, 4, Warm, 1.5f);
    }

    SKBitmap MakeKey(int w, int h, bool down, bool ivory) => Stamp(w + 2, h + 3, () =>
    {
        const int x = 1, y = 1;
        Box(x - 1, y - 1, w + 2, h + 3, 5, 0x070808);
        if (ivory) Gradient(x, y, w, h, 4, 0xF0E9D7, 0xAEAB9E, 0x686458);
        else Gradient(x, y, w, h, 4, 0x636464, 0x292A2C, 0x151617, 0x080809);
        float top = y + (down ? 3 : 1);
        float height = h - (down ? 5 : 6);
        if (ivory) Gradient(x + 1, top, w - 2, height, 3, 0xFBF6E8, 0xCDC9BF, 0xEEEAE1);
        else if (down) Gradient(x + 1, top, w - 2, height, 3, 0x151719, 0x292C2D, 0x303335);
        else Gradient(x + 1, top, w - 2, height, 3, 0x474A4B, 0x292B2D, 0x222425, 0x303233);
        Line(x + 4, top, x + w - 4, top, White, 1.2f, down ? (byte)30 : (byte)80);
        Line(x + 4, top + height - 1, x + w - 4, top + height - 1, 0xC4C5BF, 1, 39);
    });

    void Jewel(float x, float y, float r, bool on, int tint = Warm)
    {
        var id = (r, on, tint);
        if (!lights.TryGetValue(id, out var light)) lights[id] = light = MakeJewel(r, on, tint);
        c.DrawBitmap(light, x - 32, y - 32);
    }

    SKBitmap MakeJewel(float r, bool on, int tint) => Stamp(64, 64, () =>
    {
        const int x = 32, y = 32;
        Chrome(x, y, r + 2, 0x08090A, 0x313132, 0x858581);
        Ball(x, y, r + 1, 0x050608);
        Ball(x, y, r, on ? tint : 0x262629);
        Ball(x, y, r, tint, on ? (byte)180 : (byte)32);
        if (on)
        {
            Falloff(x, y, 3.6f * r, tint, 105);
            Ball(x, y, r * .56f, 0xFFFFD5, 211);
        }
        Ball(x - r * .29f, y - r * .32f, r * .27f, White, 181);
    });

    void RackCase()
    {
        Fascia(0, 0, W, 74);
        Fascia(0, 74, W, StageTop - 74);
        Fascia(0, StageBottom, W, 74);
        Gradient(0, 813, W, 31, 0, 0x080A0B, 0x151A1C, 0x111416);
        for (int i = 0; i < 2; i++)
        {
            int x = i == 0 ? 15 : W - 15;
            Screw(x, 36, 6); Screw(x, 115, 6); Screw(x, 777, 6);
        }
        Logo();
        for (int i = 0; i < 9; i++)
        {
            int x = 280 + 10 * i;
            Box(x, 26, 5, 25, 2.5f, 0x626465);
            Box(x, 25, 5, 25, 2.5f, 0x0D0E0F);
        }
        Box(394, 10, 412, 55, 7, 0x101113);
        Readout(442, 13, 316, 49);
        Box(863, 11, 307, 53, 7, 0x111213);
        Box(271, 87, 658, 59, 7, 0x111213);
        Outline(270, 86, 660, 61, 8, 0x515456, 1);
        foreach (var dial in Dial.Levels)
        {
            int x = dial.X < 600 ? 112 : 970;
            ScaleTicks(dial.X, dial.Y, 31, 5, Print, 16);
            Text(dial.Label.ToUpperInvariant(), x, 94, 15, Print, align: SKTextAlign.Left, face: legend, fit: 100);
            Readout(x - 4, 106, 129, 23, 3);
        }
        Text(Locale.Get("rack.livePatches"), 84, 767, 18, Ivory, face: wide, fit: 96);
        Text(Locale.Get("rack.patches"), 84, 788, 13, Print, face: legend, fit: 110);
        for (int i = 0; i < LiveMixer.Count; i++)
        {
            int x = PatchLeft + i * PatchWidth;
            Box(x - 3, 751, PatchButton + 6, 54, 6, 0x0F1011);
        }
    }

    void RackHeader(Display d)
    {
        Keycap(398, 15, 41, 45, d.Hot == "prev");
        Keycap(761, 15, 41, 45, d.Hot == "next");
        Icon("M 4 -6 L -2 0 L 4 6", 418, 36, Print, 2.5f);
        Icon("M -4 -6 L 2 0 L -4 6", 782, 36, Print, 2.5f);
        Text(d.Preset, 590, 37, 19, d.Hot == "preset" ? Warm : Phosphor, face: digital, max: 258);
        Icon("M -4 -2 L 0 2 L 4 -2", 736, 37, Phosphor);
        Keycap(867, 15, 166, 45, d.Hot == "routes");
        Keycap(1039, 15, 127, 45, d.Hot == "live", d.Live, true);
        Text(Locale.Get("settings.title").ToUpperInvariant(), 966, 35, 18, Print, face: legend, fit: 101);
        for (int i = 0; i < 3; i++)
        {
            int x = 886 + i * 8;
            Line(x, 26, x, 45, Print, 1.6f);
            Ball(x, i == 1 ? 40 : 32, 3, Print);
            Ball(x, i == 1 ? 40 : 32, 1.3f, 0x202125);
        }
        Jewel(1068, 36, 5.5f, d.Live, 0x67ED97);
        Text(d.Live ? Locale.Get("rack.stop") : Locale.Get("rack.live"), 1114, d.Live ? 37 : 35, 19, 0x1D2020, face: legend, fit: 82);
        foreach (var dial in Dial.Levels) LevelControl(dial, d);
        foreach (var tab in ViewTab.All)
        {
            int x = tab.Left;
            bool active = d.View == tab.View;
            Keycap(x + 1, 92, ViewTab.Width - 3, 49, d.Hot == tab.HitKey, active);
            int y = active ? 117 : 114;
            int ink = active ? 0xFFCB84 : Print;
            if (active)
            {
                Box(x + 17, 94, ViewTab.Width - 34, 3, 1.5f, Warm);
                Box(x + 16, 97, ViewTab.Width - 32, 3, 1, Warm, 42);
            }
            p.Typeface = legend; p.TextSize = 17;
            string label = tab.Label.ToUpperInvariant();
            const int labelWidth = ViewTab.Width - 48;
            float offset = (ViewTab.Width - Math.Min(labelWidth, p.MeasureText(label)) - 12) / 2;
            Icon(tab.Icon, x + offset - 4, y, ink, 1.8f);
            Text(label, x + offset + 16, y, 17, ink, align: SKTextAlign.Left, face: legend, fit: labelWidth);
        }
    }

    void LevelControl(Dial dial, Display d)
    {
        bool input = dial.X < W / 2;
        int x = input ? 112 : 970;
        RackKnob(dial, d);
        Text(dial.Text(d.Sound), x + 119, 139, 14, Phosphor, align: SKTextAlign.Right, face: digital);
        double level = input ? d.In : d.Out;
        double t = Math.Clamp(1 + Math.Log10(level + 1e-8) / 3, 0, 1);
        for (int i = 0; i < 23; i++)
        {
            int lit = input && i == 22 && level >= 1 ? 0xFF5245 : i >= 19 ? Gold : 0x8BDD9C;
            Box(x + 1 + i * 5, 112, 3.5f, 11, .65f, i < t * 23 ? lit : 0x303A38);
        }
        if (!input)
        {
            Jewel(x + 116, 94, 4.5f, d.LimiterLight, 0xFF2B22);
            Text(Locale.Get("rack.limiter"), x + 97, 94, 13, d.LimiterLight ? 0xFF7770 : Print, face: legend, fit: 34);
            Box(x + 117, 112, 3.5f, 11, .65f, d.LimiterLight ? 0xFF423B : 0x562E30);
        }
    }

    int RackKnob(Dial dial, Display d)
    {
        Rotary(dial.X, dial.Y, dial.Radius, (float)dial.Position(d.Sound), d.Hover == dial);
        return d.Hover == dial ? Gold : dial.Enabled(d.Sound) ? Phosphor : 0x9FA1A2;
    }

    void Toggle(int x, int y, string label, bool on, bool hot, float size = 12.5f, float labelWidth = 140)
    {
        Keycap(x, y - 12, 34, 25, hot, on);
        Jewel(x + 17, y - (on ? 0 : 1), 5, on);
        Text(label.ToUpperInvariant(), x + 45, y, size + 2, hot ? Warm : Print, align: SKTextAlign.Left, face: legend, fit: labelWidth);
    }
}
