using Freddie.Dsp;

namespace Freddie.App;

readonly record struct PedalFinish(int Light, int Paint, int Shadow, int Lamp = 0xFFAC54, bool Brushed = false);

// A definition is shared by every window. Only Settings owns the knob values.
// Compact pedals show the first control and put the full set under the gear.
abstract class PedalDefinition(PedalSlot slot, string key, string name, PedalFinish finish, Dial[] controls)
{
    public PedalSlot Slot => slot;
    public string Key => key;
    public string Name => name;
    public PedalFinish Finish => finish;
    public Dial[] Controls => controls;
    public abstract bool Enabled(Settings sound);
    public abstract Settings Toggle(Settings sound);
    public abstract string SwitchHint(Settings sound);
    public abstract string? SettingsHint { get; }
    public virtual string? ShortLabel => null;
    public virtual bool ReductionMeter => false;
    public virtual int Width => 208;

    public virtual Dial[] Place(int x)
    {
        var first = Controls[0];
        if (ShortLabel != null) first = first with { Label = ShortLabel };
        return [first.At(x, 376, 45, Enabled)];
    }

    public virtual void Wordmark(PanelArt art) => art.PrintPedalName(Name);
    public virtual void Decal(PanelArt art, int x) { }
}

// Placed controls and hit regions are computed once, outside drawing and input events.
sealed class PedalUnit
{
    public PedalDefinition Pedal { get; }
    public int X { get; }
    public Dial[] Knobs { get; }
    public DiChoice[] Choices { get; }
    public EffectOverlay? Overlay { get; }
    public string? GearKey { get; }
    public int Width => Pedal.Width;
    public int GearX => X + Width / 2 - 30;
    public bool HasGear => Overlay != null;
    public int Light => Pedal.Finish.Light;

    public PedalUnit(PedalDefinition pedal, int x)
    {
        Pedal = pedal;
        X = x;
        Knobs = pedal.Place(x);
        Choices = pedal is DiPedal di ? [DiChoice.Model, .. di.Choices] : [];
        if (pedal.SettingsHint != null)
        {
            GearKey = pedal.Key + "-settings";
            Overlay = new(pedal);
        }
    }
}
