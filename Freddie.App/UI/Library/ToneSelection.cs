using Freddie.Audio;
using Freddie.Localization;

namespace Freddie.App;

sealed partial class AmpWindow
{
    PresetSelection selectedPreset = PresetSelection.Initial;
    int irRate = 48000;
    string? irPath;
    internal string? CabinetPath => irPath;
    float[] impulse = Impulses.Studio(48000);

    async Task PickCabinet()
    {
        var path = await Pick(Locale.Get("library.pickIr"), "*.wav",
            Directory.Exists(BundledCabinets.Bass) ? BundledCabinets.Bass : library?.IRs);
        if (path != null) LoadCabinet(path);
    }

    internal void LoadCabinet(string? path)
    {
        var samples = path == null ? Impulses.Studio(irRate) : Impulses.Load(path, irRate);
        device?.Cabinet(samples);
        slot = 0;
        impulse = samples; irPath = path;
        compiled = default;
        designerOpen = movingMic = false;
        sound = sound with { Cab = true, Designer = sound.Designer with { Enabled = false } };
    }

    void Select(int position) => ApplyTone(PresetSelection.Recall(library?.Factory, position, sound, irPath));

    internal void OpenTone(string path) => ApplyTone(selectedPreset.Open(library?.Factory, path, sound, irPath));

    void ApplyTone(PresetSelection selection)
    {
        if (selection.Baseline.Designer.Enabled) irPath = selection.IR;
        else if (sound.Designer.Enabled || selection.IR != irPath) LoadCabinet(selection.IR);
        revision++;
        sound = selection.Baseline;
        selectedPreset = selection;
        Draw();
    }

    internal void SaveToneTo(string path)
    {
        selectedPreset = selectedPreset.Save(library ?? PresetLibrary.Default, path, sound, irPath);
        Draw();
    }
}
