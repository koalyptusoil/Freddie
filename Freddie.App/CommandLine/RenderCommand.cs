using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

readonly record struct RenderOptions(Settings Sound, string IR, int Oversampling, AnalogProfile? Analog);

static class RenderCommand
{
    public static void Run(string input, string output, ReadOnlySpan<string> args)
    {
        // Open the input first and create the output only after validation.
        // Failed options or missing IRs must not leave a partial WAV behind.
        using IAudioInput source = input == "demo" ? new Demo(48000) : new WaveInput(input);
        var options = Parse(args, path => PresetLibrary.ReadDocument(path));
        int factor = Oversampling.Resolve(source.Rate, options.Oversampling);
        var impulse = options.Sound.Designer.Enabled
            ? DesignerSources.Load(options.Sound, null, source.Rate)
            : options.IR switch
        {
            "studio" => Impulses.Studio(source.Rate),
            "off" => null,
            _ => Impulses.Load(BundledCabinets.Resolve(options.IR, Environment.CurrentDirectory), source.Rate)
        };
        using var sink = new WaveOutput(output, source.Rate);
        Renderer.Run(source, sink, options.Sound, impulse, factor, options.Analog);
    }

    // The last preset or settings file replaces all saved preferences.
    // Explicit overrides win in either order, including --oversampling auto.
    internal static RenderOptions Parse(ReadOnlySpan<string> args, Func<string, ToneDocument> load, FactoryPresets? factory = null)
    {
        ToneDocument saved = new(new SavedTone(new Settings(), null));
        string? ir = null;
        int? factor = null;
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length) throw new ArgumentException(Locale.Format("cli.missingValue", args[i]));
            string value = args[i + 1];
            switch (args[i])
            {
                case "--ir": ir = value; break;
                case "--oversampling": factor = ParseOversampling(value); break;
                case "--settings": saved = load(value); break;
                case "--preset":
                    saved = (factory ?? PresetLibrary.Default.Factory).Read(value);
                    break;
                default: throw new ArgumentException(Locale.Format("cli.unknownOption", args[i]));
            }
        }
        saved.Tone.Sound.Validate();
        var sound = saved.Tone.Sound;
        if (ir != null) sound = sound with { Designer = default };
        return new(sound, ir ?? saved.Tone.IR ?? "studio", factor ?? saved.Oversampling, saved.Analog);
    }

    static int ParseOversampling(string value) => value.ToLowerInvariant() switch
    {
        "auto" => 0, "1" => 1, "2" => 2, "4" => 4, "8" => 8,
        _ => throw new ArgumentException(Locale.Get("cli.oversampling"))
    };
}
