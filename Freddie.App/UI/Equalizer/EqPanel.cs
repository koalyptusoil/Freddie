using Freddie.Dsp;
using Freddie.Localization;
using SkiaSharp;
using static Freddie.App.EqView;

namespace Freddie.App;

sealed partial class PanelArt
{
    static readonly int[] BandColors = [0xFF7468, 0xCC8DFF, 0x829FFF, 0x54C6FF, 0x4CDFC8, 0x91DC72, 0xDFD769, 0xFFAE54];
    static readonly int[] GridHz = [20, 30, 40, 50, 60, 70, 80, 90, 100, 200, 300, 400, 500, 600, 700, 800, 900, 1000, 2000, 3000, 4000, 5000, 6000, 7000, 8000, 9000, 10000, 20000];
    static string Frequency(double hz) => hz >= 1000 ? Locale.Format("value.kilohertz", hz / 1000) : Locale.Format("value.hertz", hz);
    static string GainText(double gain) => Locale.Format("value.gain", gain);

    readonly SKBitmap eqCase = new(W, StageBottom - StageTop);

    void BuildEqualizer()
    {
        using var canvas = new SKCanvas(eqCase);
        c = canvas; c.Translate(0, -StageTop);
        Fascia(0, StageTop, W, StageBottom - StageTop);
        foreach (int x in new[] { 15, 1185 })
            foreach (int y in new[] { 183, 714 }) Screw(x, y, 5);
        Readout(508, 165, 535, 40);
        Readout(30, 210, 1052, 240, 7);
        Gradient(Left, Top, Right - Left, Bottom - Top, 0, 0x151E20, 0x101619, 0x090C0F);
        for (int i = 0; i < 8; i++)
        {
            int x = CardX(i), y = CardY(i);
            Box(x - 1, y - 1, 258, 137, 5, 0x090A0A);
            Fascia(x, y, 256, 135, 4);
            Box(x + 2, y + 1, 252, 37, 3, 0x101214, 148);
            Box(x + 215, y + 4, 36, 30, 2, BandColors[i], 55);
            for (int col = 0; col < 3; col++)
                ScaleTicks(x + 44 + 84 * col, y + 85, 23, 3, 0xCBC8BF, 12);
        }
        Readout(1088, 212, 80, 236);
        Box(1088, 454, 80, 277, 5, 0x0C0C0D);
        Fascia(1089, 455, 78, 275, 4);
        Box(SliderX - 5, SliderTop - 2, 10, SliderBottom - SliderTop + 4, 4, 0x595A5B);
        Box(SliderX - 4, SliderTop - 2, 8, SliderBottom - SliderTop + 3, 4, 0x070708);
    }

    void DrawEq(Display d, EqView view)
    {
        var eq = d.Sound.Eq;
        c.DrawBitmap(eqCase, 0, StageTop);
        Toggle(34, 185, Locale.Get("eq.title"), eq.Enabled, view.Hot.Part == EqPart.Power, 15);
        Text(eq.Enabled ? Locale.Get("eq.afterCabinet") : Locale.Get("eq.bypassed"), 230, 185, 14, eq.Enabled ? Print : Gold, true, SKTextAlign.Left, legend);
        int focus = view.Selected;
        var b = eq[focus];
        Jewel(530, 185, 4.5f, true, BandColors[focus]);
        Text(Locale.Format("eq.band", focus + 1, Shapes[(int)b.Shape]), 545, 185, 13, White, true, SKTextAlign.Left, fit: 138);
        Text(Frequency(b.Hz), 757, 185, 15, Phosphor, face: digital);
        Text(Locale.Format("eq.width", b.Q), 866, 185, 15, Phosphor, face: digital);
        Text(b.HasGain ? GainText(b.Gain) : b.Shape == EqShape.Notch ? Locale.Get("eq.notch") : Locale.Get("eq.slope"), 975, 185, 15, Phosphor, face: digital);
        Keycap(1068, 167, 100, 36, view.Hot.Part == EqPart.Reset);
        Arc(1090, 185, 6, 215, 289, Dim, 1.6f);
        Icon("M -6 -7 V -3 H -2", 1090, 185, Dim, 1.5f);
        Text(Locale.Get("eq.reset"), 1131, 183, 14, Print, face: legend, fit: 82);

        for (int db = -24; db <= 24; db += 6)
        {
            float y = Y(db);
            Line(Left, y, Right, y, db == 0 ? 0x8E9195 : 0x3B3E43);
            Text(Locale.Format("eq.tick", db), 73, y, 11, db == 0 ? White : Dim, false, SKTextAlign.Right);
        }
        foreach (int hz in GridHz)
        {
            if (hz > view.MaxHz) continue;
            float x = view.X(hz);
            bool major = hz is 20 or 50 or 100 or 200 or 500 or 1000 or 2000 or 5000 or 10000 or 20000;
            Line(x, Top, x, Bottom, major ? 0x494D52 : 0x282B30);
            if (major) Text(hz >= 1000 ? Locale.Format("eq.kilo", hz / 1000) : hz.ToString(), x, 406, 11.5f, Dim, false);
        }
        Text(Locale.Get("eq.db"), 46, Zero, 10, Dim);
        Text(Locale.Get("eq.hz"), 56, 406, 11, Dim);
        DrawResponse(view, eq);
        DrawPiano(view, eq);
        for (int i = 0; i < 8; i++) DrawBand(view, i, eq[i]);
        DrawEqOutput(view, eq.Trim, d.Out, d.LimiterLight);
    }

    void DrawResponse(EqView view, in EqSettings eq)
    {
        const int steps = (Right - Left) / 2;
        Span<double> total = stackalloc double[steps + 1];
        Span<double> frequencies = stackalloc double[steps + 1];
        total.Fill(eq.Trim);
        for (int j = 0; j <= steps; j++) frequencies[j] = view.Hz(Left + 2 * j);
        using var path = new SKPath();
        c.Save(); c.ClipRect(new SKRect(Left, Top, Right, Bottom));
        for (int i = 0; i < 8; i++)
        {
            var b = eq[i];
            if (!b.Enabled || (b.HasGain && b.Gain == 0)) continue;
            var filter = EqFilter.Design(b, view.Rate);
            path.Reset();
            path.MoveTo(Left, Zero);
            for (int j = 0; j <= steps; j++)
            {
                double db = filter.ResponseDb(frequencies[j], view.Rate);
                total[j] += db;
                path.LineTo(Left + 2 * j, Y(db));
            }
            path.LineTo(Right, Zero); path.Close();
            Fill(BandColors[i], (byte)(view.Selected == i ? 88 : 53));
            c.DrawPath(path, p);
        }
        path.Reset();
        path.MoveTo(Left, Y(total[0]));
        for (int j = 1; j <= steps; j++) path.LineTo(Left + 2 * j, Y(total[j]));
        Fill(eq.Enabled ? 0xF9F9F7 : 0x95989C); p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 2.6f;
        c.DrawPath(path, p);
        c.Restore();
        if (view.Pointer.X is >= Left and <= Right && view.Pointer.Y is >= Top and <= Bottom)
        {
            float x = (float)view.Pointer.X;
            Line(x, Top, x, Bottom, White, 1, 90);
            float center = x > Right - 176 ? x - 90 : x + 90;
            int j = (int)Math.Round((x - Left) / 2);
            double hz = frequencies[j];
            string note = BassTuning.NoteName((int)Math.Round(69 + 12 * Math.Log2(hz / 440)));
            float y = view.Pointer.Y < Top + 50 ? Bottom - 23 : Top + 22;
            Readout(center - 82, y - 14, 164, 28, 5);
            Text(Locale.Format("eq.readout", Frequency(hz), note, GainText(total[j])), center, y, 11.5f);
        }
        for (int n = 0; n <= 8; n++)
        {
            if (n == view.Selected) continue;
            int i = n == 8 ? view.Selected : n;
            var b = eq[i];
            float x = view.X(Math.Min(view.MaxHz, b.Hz)), y = NodeY(b);
            int color = BandColors[i];
            if (n == 8 || view.Hot.Index == i) Ball(x, y, 16, color, 64);
            Ball(x, y, 12.5f, 0x090A0D);
            Ball(x, y, 11, color);
            if (!b.Enabled) Ball(x, y, 9, 0x15171A);
            Text((i + 1).ToString(), x, y, 12, b.Enabled ? 0x101113 : color);
        }
    }

    void DrawPiano(EqView view, in EqSettings eq)
    {
        c.Save();
        c.ClipRect(new SKRect(Left, 420, Right, 440));
        for (int pass = 0; pass < 2; pass++)
            for (int midi = 14; midi < 138; midi++)
            {
                int key = midi % 12;
                bool black = key is 1 or 3 or 6 or 8 or 10;
                if (black != (pass == 1)) continue;
                double hz = BassTuning.Hz(midi);
                float x = view.X(hz);
                float step = view.X(hz * Math.Pow(2, 1 / 12.0)) - x;
                int color = black ? 0x101114 : 0x85898D;
                for (int i = 0; i < 8; i++)
                    if (eq[i].Enabled && Math.Abs(12 * Math.Log2(eq[i].Hz / hz)) <= .5) color = BandColors[i];
                if (black) Box(x - step * .45f, 420, step * .9f, 13, 1, color);
                else
                {
                    float left = key is 0 or 5 ? .5f : 1;
                    float right = key is 4 or 11 ? .5f : 1;
                    Box(x - left * step, 420, step * (right + left) - 1, 20, 1, color);
                }
            }
        c.Restore();
    }

    void DrawBand(EqView view, int i, EqBand b)
    {
        int x = CardX(i), y = CardY(i), color = BandColors[i];
        bool selected = view.Selected == i;
        if (selected) Outline(x, y, 256, 134, 4, color, 1.5f);
        Keycap(x + 7, y + 5, 32, 29, view.Hot == new EqHit(EqPart.BandPower, i), b.Enabled);
        int accent = b.Enabled || view.Hot == new EqHit(EqPart.BandPower, i) ? color : Dim;
        Arc(x + 23, y + 20, 7, 307, 286, accent, 2);
        Line(x + 23, y + 12, x + 23, y + 20, accent, 2);
        Text((i + 1).ToString(), x + 235, y + 20, 16, color);
        Keycap(x + 64, y + 5, 146, 29, view.Hot == new EqHit(EqPart.Shape, i));
        Text(Shapes[(int)b.Shape], x + 128, y + 18, 14, b.Enabled ? White : Dim, face: legend, fit: 114);
        Icon("M -3 -1 L 0 2 L 3 -1", x + 195, y + 18, Print, 1.5f);
        for (int col = 0; col < 3; col++)
        {
            int cx = x + 44 + 84 * col, cy = y + 85;
            var part = (EqPart)((int)EqPart.Frequency + col);
            bool available = col != 2 || b.HasGain;
            float t = (float)Position(b, part);
            var value = col switch { 0 => Frequency(b.Hz), 1 => Locale.Format("eq.qValue", b.Q), _ => b.HasGain ? GainText(b.Gain) : Locale.Get("eq.unavailable") };
            Rotary(cx, cy, 20, t, view.Hot == new EqHit(part, i), b.Enabled ? color : Dim, available);
            Text(value, cx, y + 48, 13.5f, b.Enabled && available ? White : 0xB7B9BA, face: available ? digital : regular);
            Text(col == 0 ? Locale.Get("eq.frequency") : col == 1 ? Locale.Get("eq.q") : Locale.Get("dial.gain"), cx, y + 119, 12, available ? Print : Dim, face: legend, fit: 74);
        }
    }

    void DrawEqOutput(EqView view, double trim, float peak, bool limiting)
    {
        Text(Locale.Get("eq.output"), 1128, 230, 11, Dim, fit: 70);
        double level = 20 * Math.Log10(Math.Max(1e-8, peak));
        Text(level < -72 ? Locale.Get("eq.silence") : GainText(level), 1128, 252, 12, limiting ? 0xFF7468 : White);
        LimitLamp(1128, 274, limiting);
        for (int j = 0; j < 32; j++)
        {
            float y = 434 - 4.3f * j;
            Box(1112, y, 32, 3f, 1, level < (j - 31) * 2 ? 0x32353A : j >= 28 ? Gold : 0x89DDB4);
        }
        Line(1098, 447, 1158, 447, Edge);
        Text(GainText(trim), 1128, 468, 14, Gold);
        for (int j = 0; j <= 16; j++)
        {
            float y = SliderTop + (SliderBottom - SliderTop) * j / 16f;
            Line(1124, y, 1130, y, Dim);
            if (j % 4 == 0) Text(Locale.Format("eq.tick", 24 - j * 3), 1108, y, 10, Dim);
        }
        float handle = SliderTop + (SliderBottom - SliderTop) * (float)(24 - trim) / 48;
        Box(SliderX - 14, handle - 10, 30, 31, 3, 0, 116);
        Gradient(SliderX - 14, handle - 15, 28, 30, 3, 0xFAF7EB, 0x7E7D76, 0xC9C9CB, 0xFCFBF6, 0x343537);
        Line(SliderX - 12, handle, SliderX + 12, handle, 0x141518, 3);
        Text(Locale.Get("eq.trim"), 1128, 715, 11, view.Hot.Part == EqPart.Trim ? Gold : Dim, fit: 70);
    }
}
