using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Freddie.Audio;
using Freddie.Localization;
using static Freddie.App.DialogControls;

namespace Freddie.App;

record AudioSelection(AudioConfig Audio, string? Input, string[] Outputs, string Folder);

sealed partial class AmpWindow
{
    AudioSelection CurrentSelection => new(audio, source, sinks, PresetFolder);

    async Task FolderOnlySettings(Exception audioError)
    {
        var (dialog, body) = Dialog(Locale.Get("settings.title"));
        body.Children.Add(Label(Locale.Format("audio.unavailable", audioError.Message)));
        var editor = new PresetFolderEditor(dialog, PresetFolder, DefaultPresetFolder);
        body.Children.Add(editor);
        var apply = ActionButton(Locale.Get("action.apply"), () =>
        {
            if (editor.ValidatedPath() is { } path) dialog.Close(path);
        });
        AddSettingsButtons(dialog, body, apply);
        if (await dialog.ShowDialog<string?>(this) is { } selected && !closed)
            ChangePresetFolder(selected);
    }

    static StackPanel AddSettingsButtons(Window dialog, StackPanel body, Button apply)
    {
        apply.Name = "ApplySettings";
        var cancel = new Button { Content = Locale.Get("action.cancel"), Padding = new Thickness(20, 9) };
        cancel.Click += (_, _) => dialog.Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 12 };
        buttons.Children.Add(apply); buttons.Children.Add(cancel);
        body.Children.Add(buttons);
        dialog.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) dialog.Close(); };
        return buttons;
    }

    async Task Route(bool start)
    {
        bool playing = device != null;
        var old = CurrentSelection;
        IAudioSession? probe = null;
        try { if (!playing) probe = openAudio(audio); }
        catch (Exception error) when (!start)
        {
            await FolderOnlySettings(error);
            return;
        }
        try
        {
            var ports = (device ?? probe!).Ports;
            string? startError = null;
            if (start && probe is { } candidate && AudioRouting.CanResume(ports, old))
            {
                try
                {
                    Start(candidate);
                    probe = null; // device now owns it
                    return;
                }
                catch (Exception error)
                {
                    // A listed device can still be busy or reject the saved format.
                    candidate.Dispose();
                    probe = null;
                    startError = error.Message;
                }
            }
            var selection = await ChooseAudio(ports, start, startError);
            if (selection == null || closed) return;
            bool changed = selection.Audio != old.Audio || selection.Input != source || !selection.Outputs.SequenceEqual(sinks);
            if (!start && !changed)
            {
                if (selection.Folder != old.Folder) ChangePresetFolder(selection.Folder);
                return;
            }
            if (playing) Stop();
            audio = selection.Audio; source = selection.Input; sinks = selection.Outputs;
            try
            {
                if (start || playing)
                {
                    if (probe != null && audio != old.Audio) { probe.Dispose(); probe = null; }
                    probe ??= openAudio(audio);
                    Start(probe);
                    probe = null; // device now owns it
                }
            }
            catch (Exception e)
            {
                probe?.Dispose(); probe = null;
                audio = old.Audio; source = old.Input; sinks = old.Outputs;
                if (playing)
                {
                    try
                    {
                        probe = openAudio(audio);
                        Start(probe);
                        probe = null;
                    }
                    catch (Exception restore)
                    {
                        throw new IOException(Locale.Format("audio.restoreFailed", e.Message, restore.Message));
                    }
                }
                throw;
            }
            ChangePresetFolder(selection.Folder);
        }
        finally { probe?.Dispose(); }
    }

    async Task<AudioSelection?> ChooseAudio(Ports ports, bool start, string? startError)
    {
        var (dialog, body) = Dialog(start ? Locale.Get("audio.title") : Locale.Get("settings.title"));
        body.Spacing = start ? 13 : 11;
        if (startError != null) body.Children.Add(Label(startError));
        var form = new AudioForm(ports, CurrentSelection, routingChosen);
        form.AddTo(body);
        var editor = start ? null : new PresetFolderEditor(dialog, PresetFolder, DefaultPresetFolder);
        if (editor != null) body.Children.Add(editor);
        string folder = PresetFolder;
        var apply = ActionButton(start ? Locale.Get("audio.startLive") : Locale.Get("action.apply"), () =>
        {
            if (editor != null)
            {
                if (editor.ValidatedPath() is not { } path) return;
                folder = path;
            }
            dialog.Close(true);
        });
        AddSettingsButtons(dialog, body, apply);

        void Describe() => form.Refresh(apply, start, device != null, stats);
        var shown = stats;
        void UpdateTiming(object? sender, EventArgs e)
        {
            if (stats.LatencyMs == shown.LatencyMs && stats.Frames == shown.Frames) return;
            shown = stats;
            Describe();
        }
        form.Changed += Describe;
        Describe();
        timer.Tick += UpdateTiming;
        try
        {
            if (!await dialog.ShowDialog<bool>(this)) return null;
        }
        finally { timer.Tick -= UpdateTiming; }
        if (!start && !form.Modified) return CurrentSelection with { Folder = folder };
        var selected = form.Selection(folder);
        routingChosen = true;
        return selected;
    }

    bool routingChosen;
}
