using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed class GatePedal : PedalDefinition
{
    public GatePedal() : base(PedalSlot.Gate, "gate", Locale.Get("pedal.gate"),
        new(0x89CAB0, 0x207464, 0x0A3934),
    [
        new Dial(nameof(Settings.Threshold), Locale.Get("dial.threshold"), -90, 0, s => s.Threshold, (s, v) => s with { Threshold = v }),
        new Dial(nameof(Settings.Hold), Locale.Get("dial.hold"), 0, 500, s => s.Hold, (s, v) => s with { Hold = v }, "ms"),
        new Dial(nameof(Settings.Release), Locale.Get("dial.release"), 5, 1000, s => s.Release, (s, v) => s with { Release = v }, "ms", true)
    ]) { }

    public override bool Enabled(Settings s) => s.Gate;
    public override Settings Toggle(Settings s) => s with { Gate = !s.Gate };
    public override string SwitchHint(Settings s) => Enabled(s) ? Locale.Get("hint.bypassGate") : Locale.Get("hint.enableGate");
    public override string SettingsHint => Locale.Get("hint.gate");
    public override string ShortLabel => Locale.Get("dial.thresh");
    public override void Wordmark(PanelArt art) => art.GateWordmark();
    public override void Decal(PanelArt art, int x) => art.GateDecal(x);
}

sealed partial class PanelArt
{
    internal void GateWordmark()
    {
        Text(Locale.Get("pedal.noiseTitle"), -32, 0, 22, Ivory, face: legend, fit: 58);
        Box(-3, -12, 59, 25, 1, Ivory);
        Text(Locale.Get("pedal.gateTitle"), 26, 0, 22, 0x155444, face: legend, fit: 54);
    }

    internal void GateDecal(int x)
    {
        Icon("M -80 0 H -67 L -63 -5 L -59 6 L -53 -13 L -47 14 L -43 -4 L -39 0 H -22 M 22 0 H 80", x, 535, Ivory, 2);
        Line(x + 42, 530, x + 42, 540, Ivory, 1.8f);
    }
}
