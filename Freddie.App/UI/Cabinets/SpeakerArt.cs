using Freddie.Dsp;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    void SpeakerArt(SpeakerBox box)
    {
        var (columns, rows, pitch, slot, piping) = box switch
        {
            SpeakerBox.SC10 => (2, 3, 100, 0, 0xB6B5AE),
            SpeakerBox.Kappalite => (1, 2, 137, 22, 0xB99768),
            SpeakerBox.Faital => (1, 2, 137, 22, 0xA1B2BD),
            SpeakerBox.Classic810 => (2, 4, 76, 0, 0xBEB7A0),
            SpeakerBox.Punch410 => (2, 2, 135, 22, 0x7396BA),
            _ => (1, 1, 226, 30, 0xC6B084)
        };
        int w = columns * pitch + 44, h = rows * pitch + 35 + slot;
        int left = 300 - w / 2, top = 492 - h / 2;
        c.Save();
        c.Translate(left, top);
        for (int i = 0; i < 15; i++)
        {
            Fill(0, 21);
            c.DrawOval(SKRect.Create(-46 + i * 3, h - 6 + i, w + 92 - 6 * i, 30 - i), p);
        }
        foreach (int x in new[] { 17, w - 46 }) Gradient(x, h - 1, 29, 11, 3, 0x090A0A, 0x292A2D, 0x0C0B0B);
        Gradient(0, 0, w, h, 13, 0x696865, 0x222426, 0x0C0B0D, 0x262427);
        Gradient(2, 3, w - 4, h - 6, 11, 0x333439, 0x101112, 0x232427);
        Grain(2, 2, w - 4, h - 4, 12, false);
        Outline(11, 11, w - 22, h - 22, 5, piping, 2);
        Box(13, 13, w - 26, h - 26, 4, 0x0A0B0D);
        for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                float x = 22 + pitch * (col + .5f), y = 17 + pitch * (row + .5f), r = pitch * .485f;
                Chrome(x, y, r, 0x6B6A64, 0x111214, 0x48484A);
                Chrome(x, y, r - 3, 0x0C0C0E, 0x3B3C3C, 0x0F1011);
                Chrome(x, y, r * .83f, 0x121314, 0x242629, 0x56585A);
                for (int i = 4; i < 9; i++) Arc(x, y, r * i / 10, 0, 360, 0x212224, 1);
                Chrome(x, y, r * .34f, 0x676A69, 0x262728, 0x0A0C0F);
                Arc(x, y, r * .34f, 10, 150, 0x0B0B0C, 2);
            }
        Grain(14, 14, w - 28, h - 28, 3, false, 165);
        for (int x = 15; x < w - 14; x += 4) Line(x, 14, x, h - 15 - slot, 0x030405, 1.5f, 163);
        for (int y = 15; y < h - 14 - slot; y += 4)
        {
            Line(14, y, w - 14, y, 0x090909, 1, 150);
            Line(14, y + 1, w - 14, y + 1, piping, .7f, 45);
        }
        if (slot > 0)
        {
            Box(17, h - slot - 13, w - 34, slot - 4, 2, 0x030405);
            Line(21, h - 18, w - 21, h - 18, 0x474748);
        }
        foreach (int x in new[] { 0, w - 24 })
            foreach (int y in new[] { 0, h - 22 })
            {
                Gradient(x, y, 24, 22, 5, 0x828282, 0x2C3034, 0x111315);
                Screw(x + 12, y + 11, 3);
            }
        Gradient(w - 99, 25, 78, 27, 3, piping, 0x444546, 0x898783);
        Box(w - 97, 27, 74, 23, 2, 0x1B1B1C);
        Text(Locale.Get("window.product"), w - 60, 38, 17, Ivory, face: script, fit: 66);
        c.Restore();
    }
}
