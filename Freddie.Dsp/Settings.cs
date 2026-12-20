using System.Text.Json.Serialization;
using Freddie.Localization;

namespace Freddie.Dsp;

[JsonConverter(typeof(JsonStringEnumConverter<DiModel>))]
public enum DiModel { Bdi21, MeowglassBsebby }

[JsonConverter(typeof(JsonStringEnumConverter<Voicing>))]
public enum Voicing { Cut, Flat, Boost }

[method: JsonConstructor]
public readonly record struct BsebbySettings(double Drive = .5, double Level = .5, double Blend = .55,
    double Bass = .5, double LowMid = .5, double HighMid = .5, double Treble = .5,
    Voicing Grunt = Voicing.Flat, Voicing Attack = Voicing.Flat, int LowMidHz = 500, int HighMidHz = 1500)
{
    public BsebbySettings() : this(Drive: .5) { }
}

/// <summary>Immutable control snapshot. Times are milliseconds, gains dB, mixes 0..1.
/// The four EQ controls are normalized pot positions from -1 to +1.</summary>
[method: System.Text.Json.Serialization.JsonConstructor]
public readonly record struct Settings(
    double Input = 0, double Output = -6,
    bool Gate = true, double Threshold = -57, double Hold = 55, double Release = 145,
    bool Comp = true, double KneeCenter = -20, double Ratio = 4, double Attack = 15,
    double Recovery = 120, double Makeup = 3,
    bool Drive = false, double Dirt = 18, double Tone = 3800, double Blend = .45,
    bool Amp = true, double Gain = 3, double Bass = 0, double LoMid = 0,
    double HiMid = 0, double Treble = 0, bool Bright = false, bool Deep = false,
    double Master = -3, bool Cab = true, double Mix = 1,
    bool Bdi = false, double BdiDrive = .45, double BdiPresence = .4, double BdiBlend = .55,
    double BdiLevel = .63, double BdiBass = .5, double BdiTreble = .5)
{
    public Settings() : this(Input: 0) { }
    public EqSettings Eq { get; init; } = new();
    // Bdi remains the shared slot's footswitch for existing presets.
    public DiModel Di { get; init; }
    public BsebbySettings Bsebby { get; init; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CabDesign Designer { get; init; }
    [JsonIgnore] public CabDesign Design => Designer == default ? new() : Designer;

    public void Validate()
    {
        static void Range(double x, double min, double max,
            [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(x))] string? name = null)
        {
            if (!double.IsFinite(x) || x < min || x > max)
                throw new ArgumentOutOfRangeException(name, Locale.Format("dsp.range", min, max));
        }
        Eq.Validate();
        if (Designer != default) Designer.Validate();
        Range(Input, -24, 24); Range(Output, -60, 12);
        Range(Threshold, -90, 0); Range(Hold, 0, 500); Range(Release, 5, 1000);
        Range(KneeCenter, -60, 0); Range(Ratio, 1, 20); Range(Attack, .1, 200);
        Range(Recovery, 5, 2000); Range(Makeup, -12, 24);
        Range(Dirt, 0, 42); Range(Tone, 300, 16000); Range(Blend, 0, 1);
        Range(Gain, -12, 30); Range(Master, -60, 6);
        Range(Bass, -1, 1); Range(LoMid, -1, 1); Range(HiMid, -1, 1); Range(Treble, -1, 1);
        Range(Mix, 0, 1);
        Range(BdiDrive, 0, 1); Range(BdiPresence, 0, 1); Range(BdiBlend, 0, 1);
        Range(BdiLevel, 0, 1); Range(BdiBass, 0, 1); Range(BdiTreble, 0, 1);
        if (!Enum.IsDefined(Di) || !Enum.IsDefined(Bsebby.Grunt) || !Enum.IsDefined(Bsebby.Attack) ||
            Bsebby.LowMidHz is not (250 or 500 or 1000) || Bsebby.HighMidHz is not (750 or 1500 or 3000))
            throw new ArgumentException(Locale.Get("dsp.di"));
        Range(Bsebby.Drive, 0, 1); Range(Bsebby.Level, 0, 1); Range(Bsebby.Blend, 0, 1);
        Range(Bsebby.Bass, 0, 1); Range(Bsebby.LowMid, 0, 1); Range(Bsebby.HighMid, 0, 1); Range(Bsebby.Treble, 0, 1);
    }
}
