using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed partial class AmpWindow
{
    // Slot zero is the regular working sound. Stored sounds are independent
    // of their original JSON files, with their IRs cached at the stream rate.
    LivePatch?[] patches = new LivePatch?[LiveMixer.Count];
    readonly float[]?[] patchWaves = new float[]?[LiveMixer.Count];
    int slot, revision, downKeys;
    readonly record struct ReturnPoint(int Key, int Slot, PresetSelection Preset,
        Settings Sound, string? IR, float[] Wave, CabDesign Compiled);
    ReturnPoint? held;
    internal int ActiveSlot => slot;

    void RestorePatches(LivePatch?[] saved)
    {
        patches = saved;
        for (int i = 0; i < patches.Length; i++)
        {
            patchWaves[i] = null;
            if (patches[i] is not { } patch) continue;
            try { patchWaves[i] = DesignerSources.Load(patch.Sound, patch.IR, irRate); }
            catch (Exception e) when (PresetLibrary.IsFileError(e)) { status = Locale.Format("patch.missing", i + 1); }
        }
    }

    void PreparePatches(IAudioSession session, bool rateChanged)
    {
        if (rateChanged) RestorePatches(patches);
        for (int i = 0; i < patches.Length; i++)
            if (patches[i] is { } patch && patchWaves[i] is { } wave)
                session.PreparePatch(i + 1, patch.Sound, wave);
    }

    void StorePatch(int number)
    {
        if (held != null) return;
        string name = selectedPreset.Name;
        // Capture the exact edit even when the preview has not arrived.
        var wave = PendingCabinet ? DesignerSources.Load(sound, irPath, irRate) : impulse;
        if (slot != number || PendingCabinet) device?.PreparePatch(number, sound, wave);
        patches = (LivePatch?[])patches.Clone();
        patches[number - 1] = new(name, sound, irPath);
        patchWaves[number - 1] = wave;
        Draw();
    }

    void ClearPatch(int number)
    {
        if (held != null) return;
        if (slot == number)
        {
            device?.Cabinet(impulse);
            slot = 0;
            revision++;
            Draw();
        }
        device?.PreparePatch(number, new Settings(), []);
        patches = (LivePatch?[])patches.Clone();
        patches[number - 1] = null;
        patchWaves[number - 1] = null;
        Draw();
    }

    void RecallPatch(int number, int holdKey = 0)
    {
        if (held != null || patches[number - 1] is not { } patch) return;
        if (patchWaves[number - 1] is not { } wave)
        {
            status = Locale.Format("patch.missing", number);
            Draw();
            return;
        }
        if (holdKey != 0) held = new(holdKey, slot, selectedPreset, sound, irPath, impulse, compiled);
        slot = number;
        sound = patch.Sound;
        selectedPreset = new(selectedPreset.Index, patch.Name, sound, patch.IR);
        irPath = patch.IR;
        impulse = wave;
        compiled = CabinetKey;
        CancelMicDrag();
        revision++;
        Draw();
    }

    void ReleasePatch(int key = 0)
    {
        if (held is not { } back || (key != 0 && back.Key != key)) return;
        held = null;
        slot = back.Slot;
        selectedPreset = back.Preset;
        sound = back.Sound;
        irPath = back.IR;
        impulse = back.Wave;
        compiled = back.Compiled;
        CancelMicDrag();
        revision++;
        Draw();
    }

    static int PatchKey(KeyEventArgs e) => e.PhysicalKey switch
    {
        >= PhysicalKey.Digit1 and <= PhysicalKey.Digit4 => e.PhysicalKey - PhysicalKey.Digit1 + 1,
        _ => e.Key switch
        {
            >= Key.D1 and <= Key.D4 => e.Key - Key.D1 + 1,
            >= Key.NumPad1 and <= Key.NumPad4 => e.Key - Key.NumPad1 + 1,
            Key.Space => 5,
            _ => 0
        }
    };

    void PatchDown(KeyEventArgs e, int key)
    {
        e.Handled = true;
        if ((downKeys & (1 << key)) != 0 || held != null) return;
        downKeys |= 1 << key;
        if (key == 5) RecallPatch(2, key);
        else if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0) StorePatch(key);
        else RecallPatch(key, e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? key : 0);
    }

    void PatchClick(int number, bool menuOnly)
    {
        if (held != null) return;
        if (patches[number - 1] == null) { StorePatch(number); return; }
        if (!menuOnly) { RecallPatch(number); return; }
        var menu = new ContextMenu();
        menu.Items.Add(ActionItem(Locale.Format("patch.store", number), () => { StorePatch(number); return Task.CompletedTask; }));
        if (patches[number - 1] != null)
            menu.Items.Add(ActionItem(Locale.Format("patch.clear", number), () => { ClearPatch(number); return Task.CompletedTask; }));
        menu.Open(display);
    }
}
