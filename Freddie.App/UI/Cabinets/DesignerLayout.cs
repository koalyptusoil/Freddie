using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

static class DesignerLayout
{
    public static readonly Hit[] Header =
    [
        new("amp-back", 42, 181, 119, 43), new("box-model", 117, 254, 365, 43),
        new("ir-mode", 782, 181, 131, 43), new("cab", 948, 181, 122, 43),
        new("advanced", 1090, 179, 50, 47),
        new("mic-a", 624, 254, 49, 43), new("model-a", 680, 254, 183, 43),
        new("mic-b", 898, 254, 49, 43), new("model-b", 954, 254, 183, 43),
    ];
    public static readonly Hit[] Main = [.. Header, new("map", 627, 469, 506, 189)];
    public static readonly Hit[] Advanced =
    [
        .. Header,
        new("dual", 620, 640, 116, 44), new("align", 748, 640, 111, 44),
        new("invert", 867, 640, 111, 44), new("wall", 991, 640, 145, 44)
    ];

    public static string BoxName(SpeakerBox box) => box switch
    {
        SpeakerBox.SC10 => DesignerSources.HasScience ? Locale.Get("designer.sc10") : Locale.Get("designer.closed610"),
        SpeakerBox.Kappalite => DesignerSources.HasScience ? Locale.Get("designer.kappa") : Locale.Get("designer.ported215"),
        SpeakerBox.Faital => DesignerSources.HasScience ? Locale.Get("designer.faital") : Locale.Get("designer.horn215"),
        SpeakerBox.Classic810 => Locale.Get("designer.classic"),
        SpeakerBox.Punch410 => Locale.Get("designer.punch"),
        _ => Locale.Get("designer.deep")
    };

    public static string MicName(Microphone mic) => mic switch
    {
        Microphone.SM57 => Locale.Get("designer.sm"),
        Microphone.MD421 => Locale.Get("designer.md"),
        Microphone.RE20 => Locale.Get("designer.re"),
        _ => Locale.Get("designer.u87")
    };

    static Dial Parameter(string id, string label, int x, int y, Func<CabDesign, double> read,
        Func<CabDesign, double, CabDesign> write, double min = 0, double max = 1,
        string unit = "%", Func<Settings, bool>? enabled = null) =>
        new Dial("Designer." + id, label, min, max, s => read(s.Design),
            (s, v) => s.Designer.Enabled ? s with { Designer = write(s.Design, v) } : s,
            unit, unit == "cm").At(x, y, 29, enabled);

    static Dial[] MicDials(bool b)
    {
        string id = b ? "B." : "A.";
        MicPlacement Read(CabDesign d) => b ? d.B : d.A;
        CabDesign Write(CabDesign d, MicPlacement m) => b ? d with { B = m } : d with { A = m };
        return
        [
            Parameter(id + "Position", Locale.Get("designer.position"), 681, 378, d => Read(d).Position,
                (d, v) => Write(d, Read(d) with { Position = v }), -1, 1),
            Parameter(id + "Distance", Locale.Get("designer.distance"), 814, 378, d => Read(d).DistanceCm,
                (d, v) => Write(d, Read(d) with { DistanceCm = v }), 1, 60, "cm"),
            Parameter(id + "Angle", Locale.Get("designer.angle"), 947, 378, d => Read(d).Angle,
                (d, v) => Write(d, Read(d) with { Angle = v }), 0, 60, "degrees")
        ];
    }

    static readonly Dial[] Shared =
    [
        Parameter("Blend", Locale.Get("designer.blend"), 1080, 378, d => d.Blend,
            (d, v) => d with { Blend = v }, enabled: s => s.Design.Dual),
        Parameter("Delay", Locale.Get("designer.delay"), 681, 537, d => d.DelayMs,
            (d, v) => d with { DelayMs = v }, -1, 1, "delay", s => s.Design.Dual),
        Parameter("Port", Locale.Get("designer.port"), 814, 537, d => d.Port,
            (d, v) => d with { Port = v }, enabled: s => s.Design.Ported),
        Parameter("Dynamics", Locale.Get("designer.dynamics"), 947, 537, d => d.Dynamics,
            (d, v) => d with { Dynamics = v }),
        Parameter("Room", Locale.Get("designer.room"), 1080, 537, d => d.Room, (d, v) => d with { Room = v })
    ];

    static readonly Dial[] A = [.. MicDials(false), .. Shared], B = [.. MicDials(true), .. Shared];
    public static readonly Dial[] All = [.. A, .. B.Take(3)];
    public static Dial[] Dials(bool b) => b ? B : A;
}
