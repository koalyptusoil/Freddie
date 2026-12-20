using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// The same parameter can be displayed at different positions and sizes.
// Its range, value formatting and editing behavior travel with it.
record Dial(string Id, string Label, double Min, double Max,
    Func<Settings, double> Get, Func<Settings, double, Settings> Set, string Unit = "", bool Log = false)
{
    public int X { get; private init; }
    public int Y { get; private init; }
    public int Radius { get; private init; }
    public Func<Settings, bool> Enabled { get; private init; } = _ => true;
    public Dial At(int x, int y, int radius, Func<Settings, bool>? enabled = null) =>
        this with { X = x, Y = y, Radius = radius, Enabled = enabled ?? Enabled };
    public bool Contains(double x, double y) => Math.Abs(x - X) <= Radius + 14 && Math.Abs(y - Y) <= Radius + 14;
    public double Position(Settings s) => Log ? Math.Log(Get(s) / Min) / Math.Log(Max / Min) : (Get(s) - Min) / (Max - Min);
    public Settings Adjust(Settings s, double t) =>
        Set(s, Log ? Min * Math.Pow(Max / Min, Math.Clamp(t, 0, 1)) : Min + (Max - Min) * Math.Clamp(t, 0, 1));
    public string Text(Settings s) => Unit switch
    {
        "degrees" => Locale.Format("designer.degrees", Get(s)),
        "cm" => Locale.Format("designer.cm", Get(s)),
        "delay" => Locale.Format("designer.ms", Get(s)),
        "%" => Locale.Format("value.percent", Get(s) * 100),
        "Hz" => Locale.Format("value.dialKHz", Get(s) / 1000),
        "ms" => Get(s) < 10 ? Locale.Format("value.milliseconds", Get(s)) : Locale.Format("value.wholeMilliseconds", Get(s)),
        "ratio" => Locale.Format("value.ratio", Get(s)),
        "pot" => Locale.Format("value.pot", Get(s) * 100),
        _ => Locale.Format("value.db", Get(s))
    };

    public static readonly Dial InputGain = new Dial(nameof(Settings.Input), Locale.Get("dial.inputGain"), -24, 24, s=>s.Input, (s,v)=>s with {Input=v}).At(69,116,27);

    public static readonly Dial[] Levels =
    [
        InputGain,
        new Dial(nameof(Settings.Output), Locale.Get("dial.output"), -60, 12, s=>s.Output, (s,v)=>s with {Output=v}).At(1131,116,27)
    ];
    public static readonly Dial[] Amp =
    [
        new Dial(nameof(Settings.Gain), Locale.Get("dial.gain"),-12,30,s=>s.Gain,(s,v)=>s with {Gain=v}).At(259,310,44, s => s.Amp),
        new Dial(nameof(Settings.Treble), Locale.Get("dial.treble"),-1,1,s=>s.Treble,(s,v)=>s with {Treble=v},"pot").At(393,310,44, s => s.Amp),
        new Dial(nameof(Settings.HiMid), Locale.Get("dial.highMid"),-1,1,s=>s.HiMid,(s,v)=>s with {HiMid=v},"pot").At(527,310,44, s => s.Amp),
        new Dial(nameof(Settings.LoMid), Locale.Get("dial.lowMid"),-1,1,s=>s.LoMid,(s,v)=>s with {LoMid=v},"pot").At(661,310,44, s => s.Amp),
        new Dial(nameof(Settings.Bass), Locale.Get("dial.bass"),-1,1,s=>s.Bass,(s,v)=>s with {Bass=v},"pot").At(795,310,44, s => s.Amp),
        new Dial(nameof(Settings.Master), Locale.Get("dial.volume"),-60,6,s=>s.Master,(s,v)=>s with {Master=v}).At(929,310,44, s => s.Amp)
    ];
    public static readonly Dial Cabinet = new Dial(nameof(Settings.Mix), Locale.Get("dial.mix"),0,1,s=>s.Mix,(s,v)=>s with {Mix=v},"%").At(1025,651,34, s => s.Cab);
}

record Hit(string Key, int X, int Y, int Width, int Height)
{
    public bool Contains(double x, double y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
    public static readonly Hit[] Header =
    [
        new("prev",398,15,44,44),new("preset",442,15,316,44),new("next",758,15,44,44),
        new("routes",867,15,166,45),new("live",1039,15,127,45)
    ];
    public static readonly Hit[] Tuner = [
        new("tuning",81,216,330,44),new("new-tuning",419,216,42,44),
        new("a-minus",479,216,46,44),new("a-reset",525,216,150,44),new("a-plus",675,216,46,44),
        new("mute",915,216,202,44)
    ];
    public static readonly Hit[] Amp =
    [
        new("bright",417,180,85,66),new("deep",685,180,85,66),new("amp",1012,265,100,108),
        new("input-jack",98,264,80,108)
    ];
    public static readonly Hit IrSelector = new("ir-selector", 133, 608, 429, 86);
    public static readonly Hit[] Cabinet =
    [
        new("cab", 34, 598, 92, 106), IrSelector,
        new("ir-prev", 573, 623, 45, 55), new("ir-next", 622, 623, 45, 55),
        new("designer", 685, 600, 153, 51), new("load", 685, 651, 153, 50), new("reset", 850, 628, 50, 46)
    ];
}
