using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed record MidiBinding(string Target, int Channel, int CC, int Minimum = 0, int Maximum = 100,
    bool Reverse = false, bool Pickup = false)
{
    public string Description() => Locale.Format("midi.description", Channel, CC);

    public static void Validate(MidiBinding[] bindings)
    {
        if (bindings == null) throw new InvalidDataException(Locale.Get("midi.missing"));
        var controls = new HashSet<string>();
        var sources = new HashSet<(int, int)>();
        foreach (var b in bindings)
            if (b == null || b.Target == null || !MidiTarget.All.ContainsKey(b.Target) || !controls.Add(b.Target) ||
                b.Channel is < 1 or > 16 || b.CC is < 0 or > 127 || !sources.Add((b.Channel, b.CC)) ||
                b.Minimum < 0 || b.Maximum > 100 || b.Minimum >= b.Maximum)
                throw new InvalidDataException(Locale.Get("midi.invalid"));
    }
}

sealed record MidiTarget(string Id, string Name, Dial? Knob, EqHit Eq = default)
{
    // Stable parameter keys survive changes to labels, layout and overlay size.
    public static readonly Dictionary<string, MidiTarget> All = Build(PedalLayout.Definitions);

    internal static Dictionary<string, MidiTarget> Build(IEnumerable<PedalDefinition> pedals)
    {
        var all = new Dictionary<string, MidiTarget>();
        void Add(string group, params Dial[] dials)
        {
            foreach (var d in dials)
            {
                string name = group.Length == 0 ? d.Label : Locale.Format("midi.target", group, d.Label);
                all.Add(d.Id, new(d.Id, name, d));
            }
        }
        Add("", Dial.Levels);
        Add(Locale.Get("midi.amp"), Dial.Amp);
        Add(Locale.Get("midi.cabinet"), Dial.Cabinet);
        Add(Locale.Get("designer.micA"), DesignerLayout.Dials(false)[..3]);
        Add(Locale.Get("designer.micB"), DesignerLayout.Dials(true)[..3]);
        Add(Locale.Get("designer.title"), DesignerLayout.Dials(false)[3..]);
        foreach (var pedal in pedals)
            Add(pedal.Name, pedal.Controls);

        all.Add("Eq.Trim", new("Eq.Trim", Locale.Get("midi.eqOutput"), null, new(EqPart.Trim)));
        for (int i = 0; i < 8; i++)
            foreach (var part in new[] { EqPart.Frequency, EqPart.Width, EqPart.Gain })
            {
                string key = $"Eq.Band{i + 1}.{part}";
                string name = part switch
                {
                    EqPart.Width => Locale.Get("eq.q"),
                    EqPart.Frequency => Locale.Get("midi.frequency"),
                    _ => Locale.Get("midi.gain")
                };
                all.Add(key, new(key, Locale.Format("midi.eqBand", i + 1, name), null, new(part, i)));
            }
        return all;
    }

    public double Position(Settings s) => Knob?.Position(s) ?? (Eq.Part == EqPart.Trim
        ? (s.Eq.Trim + 24) / 48 : EqView.Position(s.Eq[Eq.Index], Eq.Part));

    public Settings Apply(Settings s, EqView view, double t)
    {
        if (Knob != null) return Knob.Adjust(s, t);
        if (Eq.Part == EqPart.Trim) return s with { Eq = s.Eq with { Trim = Math.Round(48 * t - 24, 1) } };
        var band = s.Eq[Eq.Index];
        if (Eq.Part == EqPart.Gain && !band.HasGain) return s;
        return s with { Eq = s.Eq.WithBand(Eq.Index, view.AtPosition(band, Eq.Part, t)) };
    }
}

// Pickup waits until the controller crosses the current knob position. A
// preset recall or a mouse edit re-arms pickup without changing the mapping.
sealed class MidiControl(MidiBinding binding)
{
    public MidiBinding Binding => binding;
    readonly MidiTarget target = MidiTarget.All[binding.Target];
    double previous = double.NaN, lastPosition = double.NaN;
    bool caught;

    public Settings Move(Settings s, EqView view, int value)
    {
        double range = (binding.Maximum - binding.Minimum) / 100.0;
        double next = binding.Minimum / 100.0 + range * (binding.Reverse ? 127 - value : value) / 127;
        if (binding.Pickup)
        {
            double current = target.Position(s);
            if (current != lastPosition) { previous = double.NaN; caught = false; }
            lastPosition = current;
            double goal = Math.Clamp(current, binding.Minimum / 100.0, binding.Maximum / 100.0);
            caught |= Math.Abs(goal - next) <= range / 254 + 1e-9 || (previous - goal) * (next - goal) <= 0;
            previous = next;
            if (!caught) return s;
        }
        var updated = target.Apply(s, view, next);
        lastPosition = target.Position(updated);
        return updated;
    }
}
