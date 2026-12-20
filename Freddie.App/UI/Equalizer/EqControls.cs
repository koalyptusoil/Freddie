using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

enum EqPart { None, Power, Reset, Node, BandPower, Shape, Frequency, Width, Gain, Trim }
readonly record struct EqHit(EqPart Part, int Index = -1);

sealed class EqView
{
    public const int Left = 88, Right = 1056, Top = 228, Bottom = 392, Zero = 310;
    public const int SliderX = 1140, SliderTop = 498, SliderBottom = 686;
    public static readonly string[] Shapes = [Locale.Get("eq.peak"), Locale.Get("eq.lowShelf"), Locale.Get("eq.highShelf"), Locale.Get("eq.lowCut"), Locale.Get("eq.highCut"), Locale.Get("eq.notch")];
    public int Rate = 48000, Selected = 2;
    public EqHit Hot, Drag;
    public Point Pointer = new(-1, -1);
    public double MaxHz => Math.Min(20000, Rate * .49);
    public float X(double hz) => Left + (Right - Left) * (float)(Math.Log(hz / 20) / Math.Log(MaxHz / 20));
    public double Hz(double x) => Math.Clamp(20 * Math.Pow(MaxHz / 20, Math.Clamp((x - Left) / (Right - Left), 0, 1)), 20, MaxHz);
    public static float Y(double gain) => Zero - (float)Math.Clamp(gain, -24, 24) * (Bottom - Zero) / 24;
    public static double Db(double y) => Math.Clamp((Zero - y) * 24 / (Bottom - Zero), -24, 24);
    public static float NodeY(EqBand b) => b.HasGain ? Y(b.Gain) : Bottom - 16;
    public static int CardX(int i) => 32 + i % 4 * 264;
    public static int CardY(int i) => 456 + i / 4 * 141;
    public static double Position(EqBand b, EqPart part) => part switch
    {
        EqPart.Frequency => Math.Log10(b.Hz / 20) / 3,
        EqPart.Width => Math.Log(b.Q * 10) / Math.Log(120),
        _ => (b.Gain + 24) / 48
    };

    public EqBand AtPosition(EqBand b, EqPart part, double t) => part switch
    {
        EqPart.Frequency => b with { Hz = Math.Round(Math.Min(MaxHz, 20 * Math.Pow(1000, t)), 1) },
        EqPart.Width => b with { Q = Math.Clamp(Math.Round(.1 * Math.Pow(120, t), 3), .1, 12) },
        _ => b with { Gain = Math.Round(48 * t - 24, 1) }
    };

    public EqHit Hit(Point p, in EqSettings eq)
    {
        if (p.Y is >= 164 and <= 206)
        {
            if (p.X is >= 32 and <= 224) return new(EqPart.Power);
            if (p.X is >= 1068 and <= 1170) return new(EqPart.Reset);
        }
        if (p.X >= 1090 && p.Y is >= SliderTop - 15 and <= SliderBottom + 15) return new(EqPart.Trim);
        EqHit best = default;
        double distance = 19;
        for (int i = 0; i < 8; i++)
        {
            var b = eq[i];
            double d = double.Hypot(p.X - X(Math.Min(b.Hz, MaxHz)), p.Y - NodeY(b));
            if (d < distance || (d == distance && i == Selected)) { distance = d; best = new(EqPart.Node, i); }
            double x = p.X - CardX(i), y = p.Y - CardY(i);
            if (x is < 0 or > 256 || y is < 0 or > 134) continue;
            if (y < 40) return new(x is >= 64 and <= 210 ? EqPart.Shape : EqPart.BandPower, i);
            if (x > 170 && !b.HasGain) return default;
            return new(x < 86 ? EqPart.Frequency : x <= 170 ? EqPart.Width : EqPart.Gain, i);
        }
        return best;
    }
}

sealed partial class AmpWindow
{
    readonly EqView eqView = new();
    Point eqStart;
    EqSettings eqInitial;

    void SetEq(EqSettings eq)
    {
        sound = sound with { Eq = eq };
        Draw();
    }

    void EditBand(int i, EqBand b) => SetEq(sound.Eq.WithBand(i, b with { Enabled = true }) with { Enabled = true });

    void EqPress(Point p, PointerPressedEventArgs e)
    {
        var eq = sound.Eq;
        var hit = eqView.Hit(p, eq);
        int i = hit.Index;
        if (i >= 0) eqView.Selected = i;
        switch (hit.Part)
        {
            case EqPart.Power: SetEq(eq with { Enabled = !eq.Enabled }); return;
            case EqPart.Reset: SetEq(new EqSettings { Enabled = eq.Enabled }); return;
            case EqPart.BandPower:
                bool on = !eq[i].Enabled;
                SetEq(eq.WithBand(i, eq[i] with { Enabled = on }) with { Enabled = eq.Enabled || on });
                return;
            case EqPart.Shape:
                var menu = new ContextMenu();
                foreach (var shape in Enum.GetValues<EqShape>())
                {
                    var option = new MenuItem { Header = EqView.Shapes[(int)shape] };
                    option.Click += (_, _) => EditBand(i, sound.Eq[i] with { Shape = shape });
                    menu.Items.Add(option);
                }
                menu.Open(display); Draw(); return;
            case EqPart.None: return;
        }
        if (e.ClickCount >= 2)
        {
            if (hit.Part == EqPart.Trim) SetEq(eq with { Trim = 0 });
            else
            {
                var b = eq[i];
                var original = new EqSettings()[i];
                var updated = hit.Part switch
                {
                    EqPart.Node => original,
                    EqPart.Frequency => b with { Hz = original.Hz },
                    EqPart.Width => b with { Q = original.Q },
                    _ => b with { Gain = 0 }
                };
                SetEq(eq.WithBand(i, updated));
            }
            return;
        }
        eqInitial = eq; eqStart = p; eqView.Drag = hit;
        e.Pointer.Capture(display);
        if (hit.Part == EqPart.Trim) MoveEq(p, false);
        Draw();
    }

    void EqMove(Point p, bool fine)
    {
        eqView.Pointer = p;
        eqView.Hot = eqView.Hit(p, sound.Eq);
        display.Cursor = eqView.Hot.Part switch
        {
            EqPart.None => Cursor.Default,
            EqPart.Node => hand,
            EqPart.Width or EqPart.Frequency or EqPart.Gain or EqPart.Trim => adjust,
            _ => hand
        };
        if (eqView.Drag.Part != EqPart.None) MoveEq(p, fine);
        else Draw();
    }

    void MoveEq(Point p, bool fine)
    {
        var hit = eqView.Drag;
        if (hit.Part == EqPart.Trim)
        {
            double t = (EqView.SliderBottom - p.Y) / (EqView.SliderBottom - EqView.SliderTop);
            SetEq(sound.Eq with { Enabled = true, Trim = Math.Round(Math.Clamp(t * 48 - 24, -24, 24), 1) });
            return;
        }
        var b = eqInitial[hit.Index];
        if (hit.Part == EqPart.Node)
        {
            var delta = (p - eqStart) * (fine ? .2 : 1);
            double hz = eqView.Hz(eqView.X(Math.Min(b.Hz, eqView.MaxHz)) + delta.X);
            double gain = b.HasGain ? Math.Round(EqView.Db(EqView.Y(b.Gain) + delta.Y), 1) : b.Gain;
            EditBand(hit.Index, b with { Hz = Math.Round(hz, 1), Gain = gain });
        }
        else AdjustBand(hit, b, (eqStart.Y - p.Y) / (fine ? 1100 : 220));
    }

    void AdjustBand(EqHit hit, EqBand b, double delta)
    {
        double t = Math.Clamp(EqView.Position(b, hit.Part) + delta, 0, 1);
        EditBand(hit.Index, eqView.AtPosition(b, hit.Part, t));
    }

    void EqWheel(Point p, double delta, bool fine)
    {
        var hit = eqView.Hit(p, sound.Eq);
        if (hit.Part == EqPart.Trim)
        {
            SetEq(sound.Eq with { Enabled = true, Trim = Math.Clamp(sound.Eq.Trim + delta * (fine ? .1 : .5), -24, 24) });
            return;
        }
        if (hit.Part == EqPart.Node) hit = hit with { Part = EqPart.Width };
        if (hit.Part is not (EqPart.Width or EqPart.Frequency or EqPart.Gain)) return;
        eqView.Selected = hit.Index;
        AdjustBand(hit, sound.Eq[hit.Index], delta * (fine ? .0025 : .0125));
    }
}
