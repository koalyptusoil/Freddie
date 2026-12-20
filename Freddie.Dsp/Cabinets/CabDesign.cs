using System.Text.Json.Serialization;
using Freddie.Localization;

namespace Freddie.Dsp;

[JsonConverter(typeof(JsonStringEnumConverter<SpeakerBox>))]
public enum SpeakerBox { SC10, Kappalite, Faital, Classic810, Punch410, Deep115 }

[JsonConverter(typeof(JsonStringEnumConverter<Microphone>))]
public enum Microphone { MD421, SM57, RE20, U87 }

[JsonConverter(typeof(JsonStringEnumConverter<StudioWall>))]
public enum StudioWall { Felt, Wood }

// Position is the signed fraction of the cone radius from the dust cap to the rim.
// Distance is measured from the cone, not the cabinet front.
[method: JsonConstructor]
public readonly record struct MicPlacement(Microphone Mic = Microphone.MD421,
    double Position = .25, double DistanceCm = 2.54, double Angle = 0, bool Right = false)
{
    public MicPlacement() : this(Microphone.MD421) { }

    internal bool Valid(SpeakerBox box) => Enum.IsDefined(Mic) &&
        (box != SpeakerBox.Faital || Mic != Microphone.RE20) &&
        Position is >= -1 and <= 1 && DistanceCm is >= 1 and <= 60 && Angle is >= 0 and <= 60;
}

[method: JsonConstructor]
public readonly record struct CabDesign(bool Enabled = false, SpeakerBox Box = SpeakerBox.SC10,
    bool Dual = false, double Blend = .35, bool Align = true, bool Invert = false,
    double DelayMs = 0, double Port = 0, StudioWall Wall = StudioWall.Felt,
    double Room = 0, double Dynamics = 0)
{
    public CabDesign() : this(Enabled: false) { }
    public MicPlacement A { get; init; } = new();
    public MicPlacement B { get; init; } = new(Microphone.U87, .55, 15, 15, Right: true);
    [JsonIgnore] public bool Measured => Box is SpeakerBox.SC10 or SpeakerBox.Kappalite or SpeakerBox.Faital;
    [JsonIgnore] public bool Ported => Box is not (SpeakerBox.SC10 or SpeakerBox.Classic810);
    [JsonIgnore] public double RadiusCm => Box is SpeakerBox.Kappalite or SpeakerBox.Faital or SpeakerBox.Deep115 ? 19.05 : 12.7;

    public void Validate()
    {
        if (!Enum.IsDefined(Box) || !Enum.IsDefined(Wall) || !A.Valid(Box) || !B.Valid(Box)
            || !(Blend is >= 0 and <= 1 && DelayMs is >= -1 and <= 1 && Port is >= 0 and <= 1
                 && Room is >= 0 and <= 1 && Dynamics is >= 0 and <= 1))
            throw new ArgumentException(Locale.Get("designer.invalid"));
    }
}
