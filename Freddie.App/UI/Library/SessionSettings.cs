using Avalonia.Threading;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed partial class AmpWindow
{
    readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(650) };
    AppSettings? pendingSettings;
    bool dirty;
    internal string DefaultPresetFolder => (library ?? PresetLibrary.Default).Factory.Folder;
    string? customPresetFolder;
    internal string PresetFolder => customPresetFolder ?? DefaultPresetFolder;

    void ChangePresetFolder(string folder)
    {
        customPresetFolder = PresetLibrary.SamePath(folder, DefaultPresetFolder) ? null : folder;
        TrackSettings();
        FlushSettings();
    }

    AppSettings Snapshot() => new()
    {
        Patches = patches,
        PresetFolder = customPresetFolder,
        Audio = audio,
        MidiInput = midiSource,
        MidiBindings = midiBindings,
        Input = source,
        Outputs = sinks,
        Sound = sound,
        IR = irPath,
        Preset = selectedPreset.Name,
        PresetSource = selectedPreset.Source(sound, irPath),
        Chromatic = chromatic,
        Tuning = tuningIndex,
        CustomTunings = customTunings,
        CustomTuning = customTuning?.Name,
        Reference = concertA
    };

    void RestoreSettings(PresetLibrary files)
    {
        audio = new AppSettings().Audio;
        try
        {
            files.Initialize();
            var state = files.Read();
            if (state.PresetFolder is { } folder && Path.IsPathFullyQualified(folder))
                customPresetFolder = folder;
            audio = AudioDefaults.ForPlatform(state.Audio);
            midiSource = state.MidiInput;
            midiBindings = state.MidiBindings;
            source = state.Input;
            sinks = state.Outputs;
            routingChosen = sinks.Length > 0 || source != null;
            chromatic = state.Chromatic;
            tuningIndex = state.Tuning;
            customTunings = state.CustomTunings;
            customTuning = customTunings.FirstOrDefault(t => t.Name == state.CustomTuning);
            concertA = state.Reference;
            (selectedPreset, state, bool missing) = PresetSelection.Restore(files.Factory, state);
            if (missing) status = Locale.Get("settings.missingPreset");
            sound = state.Sound;
            if (sound.Designer.Enabled) irPath = state.IR;
            else if (state.IR != null)
            {
                try { LoadCabinet(state.IR); }
                catch (Exception ex) when (PresetLibrary.IsFileError(ex))
                { status = Locale.Get("settings.missingIr"); }
                sound = state.Sound;
            }
            RestorePatches(state.Patches);
            pendingSettings = Snapshot();
            saveTimer.Tick += (_, _) => FlushSettings();
        }
        catch (Exception ex) when (PresetLibrary.IsFileError(ex))
        {
            // Leave malformed settings untouched so they can be repaired.
            status = Locale.Get("settings.unavailable");
            Opened += async (_, _) => await Error(new IOException(Locale.Format("settings.autosave", files.SettingsPath, ex.Message)));
        }
    }

    void TrackSettings()
    {
        if (pendingSettings == null || held != null) return;
        var state = Snapshot();
        if (state == pendingSettings) return;
        pendingSettings = state;
        dirty = true;
        saveTimer.Stop();
        saveTimer.Start();
    }

    void FlushSettings()
    {
        saveTimer.Stop();
        if (!dirty || pendingSettings == null || library == null) return;
        try { library.Save(pendingSettings.Value); dirty = false; }
        catch (Exception e) when (PresetLibrary.IsFileError(e))
        {
            status = Locale.Get("settings.saveFailed");
            if (!closed) _ = Error(e);
        }
    }
}
