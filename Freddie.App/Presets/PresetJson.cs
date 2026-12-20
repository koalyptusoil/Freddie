using System.Text.Json;
using System.Text.Json.Serialization;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed record SavedTone(Settings Sound, string? IR);

// A session file can also be rendered as a preset. Only the session form
// carries global rendering preferences. They never enter saved tone files.
readonly record struct ToneDocument(SavedTone Tone, int Oversampling = 0, AnalogProfile? Analog = null);

static class PresetJson
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new ParameterConverter() }
    };

    // Keep the original precision when reading. Decimal writes tiny values
    // such as 0.00001 without an exponent or unnecessary trailing zeroes.
    sealed class ParameterConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            reader.GetDouble();

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) =>
            writer.WriteNumberValue((decimal)Math.Round(value, 5, MidpointRounding.AwayFromZero));
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);

    public static AppSettings Session(string text)
    {
        var state = JsonSerializer.Deserialize<AppSettings>(text, Json);
        state.Validate();
        return state;
    }

    public static ToneDocument Tone(string text, string? currentIR, Func<string?, string?> resolve, CabDesign currentDesigner = default)
    {
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new InvalidDataException(Locale.Get("settings.invalidPreset"));

        // Only legacy flat presets inherit the current IR. A wrapped preset
        // with no IR means the built-in cabinet, even when another IR is loaded.
        if (!root.TryGetProperty("Sound", out var sound))
        {
            var legacy = root.Deserialize<Settings>(Json);
            legacy.Validate();
            if (legacy.Designer == default) legacy = legacy with { Designer = currentDesigner };
            return new(new SavedTone(legacy, currentIR));
        }

        AnalogProfile? analog = null;
        int oversampling = 0;
        if (root.TryGetProperty("Audio", out var audio) && audio.ValueKind == JsonValueKind.Object)
        {
            if (audio.TryGetProperty("Oversampling", out var factor)) oversampling = factor.Deserialize<int>();
            if (audio.TryGetProperty("Analog", out var rig))
            {
                analog = rig.Deserialize<AnalogProfile>() ?? throw new InvalidDataException(Locale.Get("settings.missingAnalog"));
                analog.Validate();
            }
        }

        string? ir = root.TryGetProperty("IR", out var value) ? value.Deserialize<string>() : null;
        var tone = new SavedTone(sound.Deserialize<Settings>(Json), resolve(ir));
        tone.Sound.Validate();
        return new(tone, oversampling, analog);
    }
}
