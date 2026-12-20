using System.Text.Json.Serialization;
using Freddie.Dsp;

namespace Freddie.App;

[JsonConverter(typeof(JsonStringEnumConverter<PresetSource>))]
enum PresetSource { Session, Factory, Custom }

// Keep the recalled sound in memory. Display updates and live patches never read files.
sealed record PresetSelection(int Index, string? CustomName, Settings Baseline, string? IR)
{
    public static PresetSelection Initial { get; } = new(0, null, FactoryPresets.Originals[0].Sound, null);
    public string Name => CustomName ?? FactoryPresets.Originals[Index].Name;
    public int FactoryIndex => CustomName == null ? Index : -1;

    public bool Modified(Settings sound, string? ir) => Baseline != sound || IR != ir;

    public PresetSource Source(Settings sound, string? ir) => CustomName != null ? PresetSource.Custom :
        Modified(sound, ir) ? PresetSource.Session : PresetSource.Factory;

    public static PresetSelection Recall(FactoryPresets? factory, int position, Settings current, string? ir)
    {
        int count = FactoryPresets.Originals.Count;
        int index = (position + count) % count;
        var tone = factory?.Read(index, ir, current.Designer).Tone ??
            new SavedTone(FactoryPresets.Originals[index].Sound with { Designer = current.Designer }, ir);
        return new(index, null, tone.Sound, tone.IR);
    }

    public PresetSelection Open(FactoryPresets? factory, string path, Settings current, string? ir)
    {
        int index = factory?.IndexOfFile(path) ?? -1;
        if (index >= 0) return Recall(factory, index, current, ir);
        var tone = PresetLibrary.ReadTone(path, ir);
        return new(Index, Path.GetFileNameWithoutExtension(path), tone.Sound, tone.IR);
    }

    public PresetSelection Save(PresetLibrary files, string path, Settings sound, string? ir)
    {
        files.SaveTone(path, sound, ir);
        int index = files.Factory.IndexOfFile(path);
        return index >= 0 ? new(index, null, sound, ir) :
            new(Index, Path.GetFileNameWithoutExtension(path), sound, ir);
    }

    public static (PresetSelection Selection, AppSettings State, bool Missing) Restore(FactoryPresets factory, AppSettings state)
    {
        int index = state.PresetSource == PresetSource.Custom ? -1 : FactoryPresets.IndexOf(state.Preset);
        if (index < 0) return (new(0, state.Preset, state.Sound, state.IR), state, false);
        try
        {
            var selected = Recall(factory, index, state.Sound, state.IR);
            // Keep unsaved knob edits and legacy sessions intact on restart.
            if (state.PresetSource == PresetSource.Factory)
                state = state with { Sound = selected.Baseline, IR = selected.IR };
            return (selected, state, false);
        }
        catch (Exception e) when (PresetLibrary.IsFileError(e))
        {
            return (new(index, null, FactoryPresets.Originals[index].Sound, state.IR), state, true);
        }
    }
}
