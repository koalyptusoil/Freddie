using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed class MeowglassPedal : DiPedal
{
    public MeowglassPedal() : base(DiModel.MeowglassBsebby, Locale.Get("pedal.meow"),
        new(0x88E0CB, 0x434B50, 0x161C22, Brushed: true),
    [
        BsebbyDial(nameof(BsebbySettings.Blend), Locale.Get("dial.blend"), b => b.Blend, (b, v) => b with { Blend = v }),
        BsebbyDial(nameof(BsebbySettings.Level), Locale.Get("dial.level"), b => b.Level, (b, v) => b with { Level = v }),
        BsebbyDial(nameof(BsebbySettings.Drive), Locale.Get("dial.drive"), b => b.Drive, (b, v) => b with { Drive = v }),
        BsebbyDial(nameof(BsebbySettings.Bass), Locale.Get("dial.bass"), b => b.Bass, (b, v) => b with { Bass = v }),
        BsebbyDial(nameof(BsebbySettings.LowMid), Locale.Get("dial.loMid"), b => b.LowMid, (b, v) => b with { LowMid = v }),
        BsebbyDial(nameof(BsebbySettings.HighMid), Locale.Get("dial.hiMid"), b => b.HighMid, (b, v) => b with { HighMid = v }),
        BsebbyDial(nameof(BsebbySettings.Treble), Locale.Get("dial.treble"), b => b.Treble, (b, v) => b with { Treble = v })
    ]) { }

    static Dial BsebbyDial(string id, string label, Func<BsebbySettings, double> get,
        Func<BsebbySettings, double, BsebbySettings> set) =>
        new("Bsebby." + id, label, 0, 1, s => get(s.Bsebby),
            (s, v) => s with { Bsebby = set(s.Bsebby, v) }, "%");

    static readonly string[] voicings = [Locale.Get("di.cut"), Locale.Get("di.flat"), Locale.Get("di.boost")];
    static readonly int[] lows = [250, 500, 1000], highs = [750, 1500, 3000];
    static string Frequency(int hz) => hz >= 1000 ? Locale.Format("value.kilohertz", hz / 1000.0)
        : Locale.Format("value.hertz", hz);

    static readonly DiChoice[] choices =
    [
        new("di-grunt", Locale.Get("hint.grunt"), Locale.Get("di.grunt"), -72, 339, 60, voicings, s => (int)s.Bsebby.Grunt,
            (s, i) => s with { Bsebby = s.Bsebby with { Grunt = (Voicing)i } }),
        new("di-attack", Locale.Get("hint.attack"), Locale.Get("dial.attack"), 72, 339, 60, voicings, s => (int)s.Bsebby.Attack,
            (s, i) => s with { Bsebby = s.Bsebby with { Attack = (Voicing)i } }),
        new("di-low", Locale.Get("hint.lowMid"), Locale.Get("dial.loMid"), -49, 497, 84, lows.Select(Frequency).ToArray(), s => Array.IndexOf(lows, s.Bsebby.LowMidHz),
            (s, i) => s with { Bsebby = s.Bsebby with { LowMidHz = lows[i] } }),
        new("di-high", Locale.Get("hint.highMid"), Locale.Get("dial.hiMid"), 49, 497, 84, highs.Select(Frequency).ToArray(), s => Array.IndexOf(highs, s.Bsebby.HighMidHz),
            (s, i) => s with { Bsebby = s.Bsebby with { HighMidHz = highs[i] } })
    ];

    public override DiChoice[] Choices => choices;
    public override Dial[] Place(int x) => Controls.Select((dial, i) => i < 3
        ? dial.At(x + (i - 1) * 144, 330, 26, Enabled)
        : dial.At(x - 147 + (i - 3) * 98, 429, 25, Enabled)).ToArray();

    public override void DrawModel(PanelArt art, PedalUnit unit) => art.MeowglassLabel(unit);
}

sealed partial class PanelArt
{
    internal void MeowglassLabel(PedalUnit unit)
    {
        int x = unit.X, y = DiChoice.Model.Y;
        int cx = x - 128;
        Icon("M -11 1 L -11 -10 L -5 -5 Q 0 -7 5 -5 L 11 -10 L 11 1 Q 11 10 0 10 Q -11 10 -11 1 Z M -6 0 L -4 1 M 6 0 L 4 1 M -1 4 H 1 M -8 4 L -15 3 M -8 6 L -14 8 M 8 4 L 15 3 M 8 6 L 14 8", cx, y, unit.Light, 1.6f);
        Text(Locale.Get("pedal.meowglass"), x - 43, y - 1, 18, Ivory, face: wide);
        Text(Locale.Get("pedal.bsebby"), x + 74, y - 2, 22, unit.Light, face: script);
    }
}
