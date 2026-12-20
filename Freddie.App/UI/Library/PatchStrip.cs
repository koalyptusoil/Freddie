using Avalonia;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    const int PatchLeft = 158, PatchWidth = 255, PatchButton = 243;

    public static int PatchAt(Point p)
    {
        if (p.Y < 753 || p.Y > 803 || p.X < PatchLeft || p.X >= PatchLeft + PatchWidth * LiveMixer.Count) return 0;
        double x = p.X - PatchLeft;
        return x % PatchWidth < PatchButton ? 1 + (int)(x / PatchWidth) : 0;
    }

    public static bool PatchMenuAt(Point p) => (p.X - PatchLeft) % PatchWidth >= PatchButton - 40;

    void PatchStrip(Display d)
    {
        if (d.Holding) Jewel(130, 766, 4, true);
        for (int i = 0; i < LiveMixer.Count; i++)
        {
            int x = PatchLeft + i * PatchWidth;
            var patch = d.Patches?[i];
            bool missing = patch != null && d.PatchWaves?[i] == null;
            bool selected = d.Slot == i + 1;
            bool hot = d.Hot == $"patch{i + 1}";
            Keycap(x, 754, PatchButton, 48, hot, selected);
            int y = selected ? 779 : 777;
            Text((i + 1).ToString(), x + 22, y, 21, selected ? Warm : Print, face: wide);
            Jewel(x + 46, y, 4, selected || missing, missing ? 0xFC4A44 : Warm);
            Line(x + 200, y - 12, x + 200, y + 12, 0x101112);
            Line(x + 201, y - 12, x + 201, y + 12, 0x4A4D4F);
            if (patch == null)
            {
                Icon("M -6 0 H 6 M 0 -6 V 6", x + 221, y, hot ? Warm : Print, 1.8f);
                if (hot) Text(Locale.Get("patch.storeCurrent"), x + 125, y, 14, White, face: legend, fit: 142);
                else for (int j = 0; j < 3; j++)
                {
                    Line(x + 93, y + j * 4 - 3, x + 154, y + j * 4 - 3, 0x414244);
                    Line(x + 93, y + j * 4 - 4, x + 154, y + j * 4 - 4, 0x161719);
                }
                continue;
            }
            string name = missing ? Locale.Get("patch.noIr") : patch.Name + (selected && patch.Sound != d.Sound ? " *" : "");
            Text(name, x + 61, y, 14, missing ? 0xFF8175 : selected ? Warm : White, true, SKTextAlign.Left, max: 133);
            Icon("M -4 -2 L 0 2 L 4 -2", x + 220, y, hot ? Warm : Print, 1.6f);
        }
    }

    static string PatchHint() => Locale.Format("patch.hint",
        OperatingSystem.IsMacOS() ? Locale.Get("patch.command") : Locale.Get("patch.control"));
}
