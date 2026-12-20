using Freddie.Dsp;
using Freddie.Localization;
using SkiaSharp;
using static Freddie.App.CabinetTopView;

namespace Freddie.App;

sealed partial class PanelArt
{
    // The floor, case and grille are printed into the cached plate. The
    // microphones, their cables and the position readout move independently.
    void OverheadScene(CabinetTopView view)
    {
        Readout(621, 317, 518, 388, 9);
        c.Save();
        c.ClipRect(new SKRect(627, 323, 1133, 658));
        StudioFloor();
        int x = view.Left, w = view.Width, h = Grille - Back;
        Shadow(x + 6, Back + 11, w, h, 13, 11, 220);
        Shadow(x, Back + 4, w, h, 10, 3);
        Gradient(x, Back, w, h, 11, 0x717376, 0x1B1B1E, 0x141416, 0x070708);
        Gradient(x + 2, Back + 2, w - 4, h - 26, 9, 0x454547, 0x252427, 0x1E1D1F);
        Grain(x + 2, Back + 3, w - 4, h - 27, 9, false, 255);
        Line(x + 9, Back + 3, x + w - 9, Back + 3, 0xA1A1A2, 1, 115);
        // Recessed carry strap and chrome end brackets.
        const int y = Back + 53;
        Shadow(Center - 75, y - 11, 156, 34, 10, 5);
        Gradient(Center - 79, y - 15, 158, 32, 9, 0x141415, 0x111113, 0x666565);
        Gradient(Center - 65, y - 12, 130, 26, 7, 0x878789, 0x38383B, 0x1C1B1C, 0x0C0D0E);
        for (int i = -42; i <= 42; i += 4) Line(Center + i, y - 9, Center + i, y + 10, 0x08090A, 1.8f, 142);
        for (int side = -1; side <= 1; side += 2)
        {
            int mount = Center + side * 68;
            Gradient(mount - 13, y - 18, 26, 36, 5, 0xE2DFD9, 0x4C4C50, 0xD0CCC2, 0x49494C);
            Gradient(mount - 10, y - 14, 20, 28, 4, 0x92918E, 0x39383A);
            Screw(mount, y - 8, 4);
            Screw(mount, y + 8, 4);
        }
        // The grille is the reference for distance. Driver centers have
        // small white registration marks in the front piping.
        Gradient(x + 5, Grille - 24, w - 10, 23, 3, 0xA39F96, 0x1D1D1C, 0x090909, 0x252429);
        for (int i = x + 16; i < x + w - 15; i += 4)
            Line(i, Grille - 20, i, Grille - 3, 0xA3A098, 1.3f, 100);
        for (int i = Grille - 19; i < Grille - 2; i += 4)
            Line(x + 9, i, x + w - 9, i, 0x040405, 1.4f);
        Line(x + 14, Grille - 1, x + w - 14, Grille - 1, 0x827E77, 1.5f);
        int drivers = view.Pair ? 2 : 1;
        for (int i = 0; i < drivers; i++)
        {
            int axis = Center - view.Span + (2 * i + 1) * view.Span / drivers;
            Box(axis - 2, Grille - 10, 4, 9, 1, Ivory);
        }
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
            {
                int left = i == 0 ? x : x + w - 32, top = j == 0 ? Back : Grille - 29;
                Gradient(left, top, 32, 29, 7, 0x777777, 0x333538, 0x0C0D0E);
                Outline(left + 1, top + 1, 30, 27, 6, 0x191A1B, 1);
                Screw(left + 16, top + 14, 4);
            }
        c.Restore();
    }

    void StudioFloor()
    {
        var random = new Random(121);
        for (int i = 0; i < 8; i++)
        {
            int y = 319 + i * 44;
            int baseColor = i % 3 == 0 ? 0x82583C : i % 3 == 1 ? 0x765137 : 0x67452F;
            Gradient(625, y, 510, 44, 0, 0xAB825B, baseColor, baseColor, 0x4B3021);
            Grain(625, y, 510, 44, 0, true, 155);
            for (int j = 0; j < 35; j++)
            {
                int start = random.Next(475, 1090), row = y + random.Next(3, 41);
                Line(start, row, start + random.Next(40, 265), row + random.Next(-2, 3), j % 2 == 0 ? 0xFBC990 : 0x2F190D, .8f, 29);
            }
            int edge = 660 + i * 191 % 437;
            Line(edge, y, edge, y + 44, 0x2C1D16, 1.3f, 184);
            Line(edge + 1, y, edge + 1, y + 44, 0xBE9064, 1, 132);
            Line(625, y, 1135, y, 0x261A12, 1.3f);
        }
        using var shade = SKShader.CreateRadialGradient(new SKPoint(Center, 477), 336,
            [Color(0x100A05, 0), Color(0x0E0C0B, 60), Color(0x080708, 195)], [0, .65f, 1], SKShaderTileMode.Clamp);
        Fill(White);
        p.Shader = shade;
        c.DrawRect(new SKRect(625, 322, 1134, 660), p);
        p.Shader = null;
    }

    void MicPlacementPanel(Display data)
    {
        var design = data.Sound.Design;
        var view = new CabinetTopView(design.Box);
        var mic = data.MicB ? design.B : design.A;
        c.Save();
        c.ClipRect(new SKRect(627, 323, 1133, 658));
        if (design.Dual) DrawMic(view, data.MicB ? design.A : design.B, !data.MicB, false);
        DrawMic(view, mic, data.MicB, true);
        c.Restore();
        Line(627, 659, 1133, 659, 0x535353);
        string name = data.MicB ? Locale.Get("designer.micB") : Locale.Get("designer.micA");
        Text(Locale.Format("designer.placement", name, mic.Position * 100, mic.DistanceCm, mic.Angle),
            Center, 678, 17, data.MicB ? Warm : Phosphor, face: digital, fit: 465);
    }

    void DrawMic(CabinetTopView view, MicPlacement mic, bool b, bool selected)
    {
        var tip = view.Marker(mic);
        float x = (float)tip.X, y = (float)tip.Y;
        int tint = b ? Warm : Phosphor;
        float angle = (float)Rotation(mic);
        float w = mic.Mic switch { Microphone.SM57 => 10, Microphone.MD421 => 16, Microphone.RE20 => 15, _ => 18 };
        float length = mic.Mic == Microphone.SM57 ? 74 : 88;
        // Route the cable back toward the foot of the stage in screen
        // coordinates, independent of the mic's off-axis rotation.
        float dx = -MathF.Sin(angle * MathF.PI / 180), dy = MathF.Cos(angle * MathF.PI / 180);
        float u = x + dx * (length + 14), v = y + dy * (length + 14);
        using var cable = new SKPath();
        cable.MoveTo(u, v);
        cable.CubicTo(u + 60 * dx, v + 60 * dy, u + (b ? 56 : -56), v + 54, u + (b ? 80 : -80), v + 172);
        Fill(0x090A0A); p.Style = SKPaintStyle.Stroke; p.StrokeWidth = 7;
        c.DrawPath(cable, p);
        p.StrokeWidth = 1.6f; p.Color = Color(0x4B4946);
        c.DrawPath(cable, p);
        c.Save();
        c.Translate(x, y);
        c.RotateDegrees(angle);
        Shadow(-w + 5, 7, 2 * w, length + 10, 8, 5, 169);
        MicBarrel(8, length - 5, 23, false);
        MicBarrel(6, length + 12, 10, false);
        bool chrome = mic.Mic is Microphone.RE20 or Microphone.U87;
        MicBarrel(w * .74f, 19, length - 19, chrome);
        float grille = mic.Mic switch { Microphone.SM57 => 22, Microphone.RE20 => 54, _ => 40 };
        MicBarrel(w, 0, grille, chrome);
        for (int i = 3; i < grille - 2; i += 3)
            Line(-w + 2, i, w - 2, i, 0x090A0B, 1.6f, 218);
        if (mic.Mic == Microphone.U87)
        {
            for (int i = -14; i < 16; i += 3) Line(i, 3, i, grille - 3, 0xD2CEC4, 1, 94);
            Line(0, 1, 0, grille - 1, 0xF0E6D3, 2.6f);
        }
        if (mic.Mic == Microphone.RE20)
            for (int i = 0; i < 5; i++) Line(-w + 2, 26 + i * 5, w - 2, 26 + i * 5, 0x9E9A91, 2.5f);
        Box(-w * .76f, grille + 1, 1.52f * w, selected ? 5 : 3, 1, tint);
        Text(b ? Locale.Get("designer.b") : Locale.Get("designer.a"), 0, grille + 16, 12,
            chrome ? 0x141516 : tint, face: wide);
        c.Restore();
    }

    void MicBarrel(float radius, float y, float height, bool chrome)
    {
        var colors = chrome
            ? new[] { Color(0x262727), Color(0xCAC6B8), Color(0xF2EDDD), Color(0x98978F), Color(0x494949) }
            : new[] { Color(0x080809), Color(0x414345), Color(0x5D5D5F), Color(0x252628), Color(0x070708) };
        using var finish = SKShader.CreateLinearGradient(new(-radius, 0), new(radius, 0),
            colors, [0, .12f, .31f, .63f, 1], SKShaderTileMode.Clamp);
        Fill(White); p.Shader = finish;
        c.DrawRoundRect(SKRect.Create(-radius, y, radius * 2, height), 4, 4, p);
        Outline(-radius, y, radius * 2, height, 4, 0x131416, 1);
    }
}
