using System.Text.Json.Serialization;
using Freddie.Localization;

namespace Freddie.Dsp;

[JsonConverter(typeof(JsonStringEnumConverter<EqShape>))]
public enum EqShape { Peak, LowShelf, HighShelf, LowCut, HighCut, Notch }

[method: JsonConstructor]
public readonly record struct EqBand(double Hz, double Q = 1, double Gain = 0, EqShape Shape = EqShape.Peak, bool Enabled = true)
{
    [JsonIgnore] public bool HasGain => Shape is EqShape.Peak or EqShape.LowShelf or EqShape.HighShelf;
}

// Fixed-size value fields keep the control snapshot blittable across the worker pipe.
public readonly record struct EqSettings
{
    public EqSettings() { }
    public bool Enabled { get; init; }
    public double Trim { get; init; }
    public EqBand Band1 { get; init; } = new(32, .707, Shape: EqShape.LowCut, Enabled: false);
    public EqBand Band2 { get; init; } = new(80);
    public EqBand Band3 { get; init; } = new(180);
    public EqBand Band4 { get; init; } = new(400);
    public EqBand Band5 { get; init; } = new(900);
    public EqBand Band6 { get; init; } = new(2000);
    public EqBand Band7 { get; init; } = new(5000);
    public EqBand Band8 { get; init; } = new(11000, .707, Shape: EqShape.HighCut, Enabled: false);

    public EqBand this[int i] => i switch
    {
        0 => Band1,
        1 => Band2,
        2 => Band3,
        3 => Band4,
        4 => Band5,
        5 => Band6,
        6 => Band7,
        7 => Band8,
        _ => throw new ArgumentOutOfRangeException(nameof(i))
    };

    public EqSettings WithBand(int i, EqBand band) => i switch
    {
        0 => this with { Band1 = band },
        1 => this with { Band2 = band },
        2 => this with { Band3 = band },
        3 => this with { Band4 = band },
        4 => this with { Band5 = band },
        5 => this with { Band6 = band },
        6 => this with { Band7 = band },
        7 => this with { Band8 = band },
        _ => throw new ArgumentOutOfRangeException(nameof(i))
    };

    public void Validate()
    {
        if (!(Trim >= -24 && Trim <= 24)) throw new ArgumentOutOfRangeException(nameof(Trim));
        for (int i = 0; i < 8; i++)
        {
            var b = this[i];
            if (!(b.Hz >= 20 && b.Hz <= 20000 && b.Q >= .1 && b.Q <= 12 && b.Gain >= -24 && b.Gain <= 24
                && b.Shape is >= EqShape.Peak and <= EqShape.Notch))
                throw new ArgumentException(Locale.Format("dsp.eqBand", i + 1));
        }
    }
}
