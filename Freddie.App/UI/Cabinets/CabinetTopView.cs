using Avalonia;
using Freddie.Dsp;

namespace Freddie.App;

// The front lip faces the bottom of the panel. Each driver uses its own
// center-to-edge capture set, mirrored on the two halves of the cone.
readonly record struct CabinetTopView(SpeakerBox Box)
{
    public const int Center = 880, Back = 339, Grille = 473, Near = 479, Far = 601;
    public bool Pair => Box is SpeakerBox.SC10 or SpeakerBox.Classic810 or SpeakerBox.Punch410;
    public int Span => Pair ? 178 : 130;
    public int Left => Center - Span - 26;
    public int Width => 2 * (Span + 26);

    public Point Marker(MicPlacement m)
    {
        double radius = Pair ? Span * .5 : Span;
        double axis = Pair ? Center + (m.Right ? radius : -radius) : Center;
        return new(axis + radius * m.Position, Near + (Far - Near) * Math.Log(m.DistanceCm) / Math.Log(60));
    }

    public MicPlacement Place(MicPlacement m, Point p)
    {
        double x = Math.Clamp((p.X - Center) / Span, -1, 1);
        bool right = x >= 0;
        return m with
        {
            Right = Pair ? right : m.Right,
            Position = Pair ? x * 2 + (right ? -1 : 1) : x,
            DistanceCm = Math.Pow(60, Math.Clamp((p.Y - Near) / (Far - Near), 0, 1))
        };
    }

    public static double Rotation(MicPlacement m) => m.Position >= 0 ? -m.Angle : m.Angle;

    public double GripDistance(MicPlacement m, Point p)
    {
        var tip = Marker(m);
        double radians = Rotation(m) * Math.PI / 180;
        var unit = new Vector(-Math.Sin(radians), Math.Cos(radians));
        var delta = (Vector)(p - tip);
        double along = Math.Clamp(delta.X * unit.X + delta.Y * unit.Y, 0, 84);
        return (delta - along * unit).Length;
    }
}
