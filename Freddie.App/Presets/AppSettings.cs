using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

readonly record struct AppSettings
{
    public AppSettings() { }
    public AudioConfig Audio { get; init; } = new(AudioConfig.PlatformDriver, OperatingSystem.IsLinux() ? 128 : 0, 48000);
    public string? MidiInput { get; init; }
    public MidiBinding[] MidiBindings { get; init; } = [];
    public string? Input { get; init; }
    public string[] Outputs { get; init; } = [];
    public LivePatch?[] Patches { get; init; } = new LivePatch?[LiveMixer.Count];
    public string? PresetFolder { get; init; }
    public string Preset { get; init; } = FactoryPresets.Originals[0].Name;
    public PresetSource PresetSource { get; init; }
    public Settings Sound { get; init; } = new();
    public string? IR { get; init; }
    public bool Chromatic { get; init; } = true;
    public int Tuning { get; init; }
    public BassTuning[] CustomTunings { get; init; } = [];
    public string? CustomTuning { get; init; }
    public int Reference { get; init; } = 440;

    // Apply the same path policy to the working cabinet and every live slot.
    public AppSettings MapCabinets(Func<string?, string?> map) => this with
    {
        IR = map(IR),
        Patches = Patches.Select(p => p == null ? null : p with { IR = map(p.IR) }).ToArray()
    };

    public void Validate()
    {
        Sound.Validate();
        if (Audio?.Analog == null) throw new InvalidDataException(Locale.Get("settings.missingAnalog"));
        Audio.Analog.Validate();
        MidiBinding.Validate(MidiBindings);
        if (CustomTunings == null) throw new InvalidDataException(Locale.Get("settings.missingTunings"));
        var names = TuningNotes.FactoryNames();
        foreach (var tuning in CustomTunings)
        {
            if (TuningNotes.Error(tuning, names) is { } error) throw new InvalidDataException(error);
            names.Add(tuning.Name);
        }
        string? selected = CustomTuning;
        if (selected != null && !CustomTunings.Any(t => t.Name == selected))
            throw new InvalidDataException(Locale.Get("settings.missingTuning"));
        if (Patches is not { Length: LiveMixer.Count }) throw new InvalidDataException(Locale.Get("settings.invalidPatches"));
        foreach (var patch in Patches) patch?.Sound.Validate();
        if (!Enum.IsDefined(PresetSource) || Audio is not { Frames: >= 0 and <= 65536, Rate: >= 8000 and <= 192000, Driver.Length: > 0 }
            || !Oversampling.Valid(Audio.Oversampling) || !Enum.IsDefined(Audio.Processing) || !Enum.IsDefined(Audio.Mode) || Outputs is not { Length: <= 2 } || Outputs.Any(string.IsNullOrWhiteSpace)
            || string.IsNullOrWhiteSpace(Preset) || Tuning < 0 || Tuning >= BassTuning.Tunings.Count
            || Reference is < 430 or > 450)
            throw new InvalidDataException(Locale.Get("settings.invalid"));
    }
}
