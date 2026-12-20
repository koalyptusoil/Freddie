using System.Globalization;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    void CabinetSelector(Display d)
    {
        Text(Locale.Get("cabinet.title").ToUpperInvariant(), 79, 616, 19, Print, face: legend, fit: 89);
        PushSwitch(92, 661, d.Sound.Cab, d.Hot == "cab", 21);

        var field = Hit.IrSelector;
        bool hot = d.Hot == field.Key;
        if (hot) Outline(field.X, field.Y, field.Width, field.Height, 4, Warm, 1);
        int ink = hot ? Warm : d.Sound.Cab ? Phosphor : Dim;
        int x = field.X + 20, width = field.Width - 65;
        Text(d.Cabinet.Source, x, 633, 15, d.Sound.Cab ? Print : Dim, false,
            SKTextAlign.Left, max: width);
        Text(ShortName(d.Cabinet.Name, width), x, 665, 22, ink,
            align: SKTextAlign.Left, face: digital, max: width, fit: width);
        Icon("M -5 -3 L 0 2 L 5 -3", field.X + field.Width - 25, 652, ink, 2.3f);

        Keycap(573, 623, 45, 55, d.Hot == "ir-prev");
        Keycap(622, 623, 45, 55, d.Hot == "ir-next");
        Icon("M 4 -6 L -2 0 L 4 6", 595, 649, Print, 2.5f);
        Icon("M -4 -6 L 2 0 L -4 6", 644, 649, Print, 2.5f);
    }

    // IR packs often put the microphone, distance or take at the end of
    // the filename. Keep those differences visible when space runs out.
    string ShortName(string name, float width)
    {
        p.TextSize = 16; // Minimum size before shortening the middle.
        p.Typeface = digital.ContainsGlyphs(name) ? digital : regular;
        if (p.MeasureText(name) <= width) return name;
        var starts = StringInfo.ParseCombiningCharacters(name);
        for (int n = Math.Min(42, starts.Length - 1); n > 1; n--)
        {
            string text = name[..starts[n / 2]] + "…" + name[starts[^(n - n / 2)]..];
            if (p.MeasureText(text) <= width) return text;
        }
        return "…";
    }
}
