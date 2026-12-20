using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed class CompressorPedal : PedalDefinition
{
    public CompressorPedal() : base(PedalSlot.Compressor, "comp", Locale.Get("pedal.compressor"),
        new(0xD5ADDB, 0x754779, 0x42243F),
    [
        new Dial(nameof(Settings.KneeCenter), Locale.Get("dial.threshold"), -60, 0, s => s.KneeCenter, (s, v) => s with { KneeCenter = v }),
        new Dial(nameof(Settings.Ratio), Locale.Get("dial.ratio"), 1, 20, s => s.Ratio, (s, v) => s with { Ratio = v }, "ratio", true),
        new Dial(nameof(Settings.Attack), Locale.Get("dial.attack"), .1, 200, s => s.Attack, (s, v) => s with { Attack = v }, "ms", true),
        new Dial(nameof(Settings.Recovery), Locale.Get("dial.release"), 5, 2000, s => s.Recovery, (s, v) => s with { Recovery = v }, "ms", true),
        new Dial(nameof(Settings.Makeup), Locale.Get("dial.makeup"), -12, 24, s => s.Makeup, (s, v) => s with { Makeup = v })
    ]) { }

    public override bool Enabled(Settings s) => s.Comp;
    public override Settings Toggle(Settings s) => s with { Comp = !s.Comp };
    public override string SwitchHint(Settings s) => Enabled(s) ? Locale.Get("hint.bypassComp") : Locale.Get("hint.enableComp");
    public override string SettingsHint => Locale.Get("hint.compressor");
    public override string ShortLabel => Locale.Get("dial.thresh");
    public override bool ReductionMeter => true;
    public override void Wordmark(PanelArt art) => art.CompressorWordmark();
    public override void Decal(PanelArt art, int x) => art.CompressorDecal(x);
}

sealed partial class PanelArt
{
    internal void CompressorWordmark()
    {
        c.RotateDegrees(-5);
        Text(Locale.Get("pedal.compressor"), 0, 1, 27, 0x3E2338, face: script, fit: 142);
        Text(Locale.Get("pedal.compressor"), 0, -1, 27, Ivory, face: script, fit: 142);
        Icon("M -56 16 Q -4 11 55 17 Q 31 15 -22 19", 2, 0, Ivory, 1.4f);
    }

    internal void CompressorDecal(int x)
    {
        foreach (int sign in new[] { -1, 1 })
            for (int i = 0; i < 3; i++)
                Line(x + sign * 22, 530 + i * 5, x + sign * (77 - i * 8), 530 + i * 5, Ivory, 2);
    }

    static string ReductionText(Display d) => !d.Sound.Comp || d.Reduction < .05f ? Locale.Get("pedal.reductionZero") : Locale.Format("pedal.reduction", d.Reduction);

    // Both meters read from zero on the right, before makeup gain.
    void ReductionBar(Display d, float x, float y, int steps, float pitch, float thickness)
    {
        float db = d.Sound.Comp ? d.Reduction : 0;
        float peak = d.Sound.Comp ? d.ReductionPeak : 0;
        int marker = Math.Clamp((int)(peak * steps / 24), 0, steps - 1);
        for (int i = 0; i < steps; i++)
        {
            bool lit = db >= (i + .5f) * 24 / steps;
            int color = lit ? i >= steps * 3 / 4 ? 0xFF8050 : Gold : 0x333539;
            if (i == marker && peak > db + .5f) color = 0xFFE1A6;
            Box(x - (i + 1) * pitch + 1, y, pitch - 2, thickness, 1, color);
        }
    }

    void PedalMeter(Display d, int x)
    {
        Text(Locale.Get("pedal.gr"), x - 72, 498, 12, Ivory, face: legend);
        ReductionBar(d, x + 21, 492, 16, 5, 13);
        Text(ReductionText(d), x + 53, 498, 12, Warm, face: digital);
    }
}
