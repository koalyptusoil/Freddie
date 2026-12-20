using Avalonia;
using Freddie.Dsp;

namespace Freddie.App;

sealed class PedalLayout
{
    // Register a pedal once. Its order comes from the DSP, and MIDI sees
    // the controls of every model even while a different DI is selected.
    public static IReadOnlyList<PedalDefinition> Definitions { get; } =
    [
        new GatePedal(), new BdiPedal(), new MeowglassPedal(), new CompressorPedal(), new DrivePedal()
    ];

    public static DiChoice ModelSelector { get; } = DiChoice.ForModels(Definitions.OfType<DiPedal>());

    static readonly Dictionary<DiModel, PedalLayout> layouts = Enum.GetValues<DiModel>()
        .ToDictionary(model => model, model => new PedalLayout(Resolve(model)));

    static PedalDefinition[] Resolve(DiModel model)
    {
        var active = Definitions.Where(p => p is not DiPedal di || di.Model == model).ToDictionary(p => p.Slot);
        PedalSlot[] order = [.. PedalOrder.Input, .. PedalOrder.Preamp];
        return order.Select(slot => active[slot]).ToArray();
    }

    public static PedalLayout For(DiModel model) => layouts[model];
    internal const int Margin = 36, Gap = 30;
    internal const int CenterY = (PanelArt.StageTop + PanelArt.StageBottom) / 2;
    readonly Dictionary<string, PedalAction> actions = new(StringComparer.Ordinal);
    public PedalUnit[] Units { get; }
    public Dial[] Dials { get; }
    public PedalUnit Di { get; }
    public int Width { get; }
    public double Scale { get; }

    internal PedalLayout(PedalDefinition[] pedals)
    {
        int left = Margin;
        Units = new PedalUnit[pedals.Length];
        for (int i = 0; i < pedals.Length; i++)
        {
            var pedal = pedals[i];
            var unit = new PedalUnit(pedal, left + pedal.Width / 2);
            Units[i] = unit;
            actions.Add(pedal.Key, new(pedal));
            if (unit.GearKey != null) actions.Add(unit.GearKey, new(pedal, Overlay: unit.Overlay));
            foreach (var choice in unit.Choices) actions.Add(choice.Key, new(pedal, Choice: choice));
            left += pedal.Width + Gap;
        }
        Di = Units.Single(unit => unit.Pedal.Slot == PedalSlot.Di);
        Dials = Units.SelectMany(unit => unit.Knobs).ToArray();
        Width = left - Gap + Margin;
        Scale = Math.Min(1, (double)PanelArt.W / Width);
    }

    // A wider board scales as one piece. The header, patches and settings
    // overlays stay at rack scale. The inverse is shared by mouse and MIDI.
    public Point ToBoard(Point p) => new(p.X / Scale, (p.Y - CenterY) / Scale + CenterY);
    public Rect ToRack(Rect r) => new(r.X * Scale, (r.Y - CenterY) * Scale + CenterY, r.Width * Scale, r.Height * Scale);

    public Dial? FindDial(Point point)
    {
        var p = ToBoard(point);
        foreach (var dial in Dials)
            if (dial.Contains(p.X, p.Y)) return dial;
        return null;
    }

    public string? KeyAt(Point point)
    {
        var p = ToBoard(point);
        foreach (var unit in Units)
        {
            foreach (var choice in unit.Choices)
                if (choice.Bounds(unit.X).Contains(p)) return choice.Key;
            if (unit.HasGear && Math.Abs(p.X - unit.GearX) <= 22 && Math.Abs(p.Y - 272) <= 22)
                return unit.GearKey;
            if (Math.Abs(p.X - unit.X) <= 54 && p.Y is >= 522 and <= 641) return unit.Pedal.Key;
        }
        return null;
    }

    public PedalAction? ActionFor(string key) => actions.GetValueOrDefault(key);
}
