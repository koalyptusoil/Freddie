using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Freddie.App;
using Freddie.Audio;
using Freddie.Dsp;
using static DesktopInput;
using static TestAssert;

sealed class LibraryTests(PresetLibrary files, Settings tone, string ir)
{
    readonly string presetFile = Path.Combine(files.User, "My sound.json");

    public static void Run(EqSettings eqState, TestArtifacts output)
    {
        var temp = Directory.CreateTempSubdirectory("Freddie-");
        try
        {
            var files = new PresetLibrary(Path.Combine(temp.FullName, "Freddie Data"));
            files.Initialize();
            Check(File.Exists(files.SettingsPath) && Directory.Exists(files.User) && Directory.Exists(Path.Combine(files.IRs, "User"))
                && !Directory.EnumerateFiles(files.IRs, "*", SearchOption.AllDirectories).Any()
                && !Directory.Exists(Path.Combine(files.IRs, "Factory")), "initialize settings and personal folders without copying cabinets");
            string shipped = PresetFileTests.VerifyCabinets(files);
            PresetFileTests.VerifyTuningValidation();
            var pref = new AudioConfig(AudioConfig.PlatformDriver, 512, 48000) { Analog = new(15, 8.1, 8.3, 503) };
            var folder = Directory.CreateDirectory(Path.Combine(files.IRs, "User", "On stage"));
            var ir = Path.Combine(folder.FullName, "Bass.WAV");
            using (var wav = new WaveOutput(ir, 48000)) wav.Write([.75f, .25f]);
            var precisionFile = Path.Combine(temp.FullName, "Precision.json");
            PresetFileTests.VerifyPrecision(files, ir, precisionFile);
            var tone = new Settings(Drive: true, Bdi: true, Cab: false, BdiBlend: .4) { Eq = eqState };
            var moved = Path.Combine(temp.FullName, "Moved");
            (files, ir) = PresetFileTests.MoveLibrary(files, ir, tone, pref, moved);
            var tests = new LibraryTests(files, tone, ir);
            tests.VerifyStartupRecovery();
            tests.VerifyFolderSelection(Path.Combine(temp.FullName, "Custom presets"));
            tests.VerifyMenusAndSave(shipped, output);
            tests.VerifyRestoredSession(pref);
            tests.VerifyFallback();
        }
        finally { temp.Delete(true); }
    }

    void VerifyStartupRecovery()
    {
        var saved = files.Read();
        files.Save(saved with { Input = "unplugged" });
        var driver = new MockAudio();
        var window = new AmpWindow(_ => driver, files);
        window.Show(); Pump();
        Check(!driver.Running && SelectBox(window, "Instrument").SelectedIndex == 0,
            "a missing input opens routing without selecting another device");
        CancelStartup(window);
        window.Close();
        Check(files.Read().Input == "unplugged", "cancelling keeps the saved route for the next launch");

        files.Save(saved);
        int attempts = 0;
        window = new AmpWindow(_ => ++attempts == 1 ? new MockAudio { Busy = true } : driver, files);
        window.Show(); Pump();
        Check(SelectBox(window, "Instrument").SelectedIndex == 1 &&
            window.OwnedWindows.Single().GetVisualDescendants().OfType<TextBlock>().Any(b => b.Text == "Device busy"),
            "a failed start explains the problem in the routing menu");
        Confirm(window);
        Check(attempts == 2 && driver.Running && driver.Input == "bass", "Start retries with a fresh stream");
        window.Close();
    }

    void VerifyFolderSelection(string custom)
    {
        var chooser = new AmpWindow(_ => new MockAudio(), files);
        chooser.Show(); Pump();
        Click(chooser, new(1005, 37));
        Check(FolderField(chooser).Text == files.Factory.Folder, "existing settings default to Freddie Data/Presets");
        FolderField(chooser).Text = "relative/path";
        Confirm(chooser);
        Check(chooser.OwnedWindows.Any() && chooser.PresetFolder == files.Factory.Folder, "invalid folder keeps settings open without changing the destination");
        FolderField(chooser).Text = custom;
        Confirm(chooser);
        Check(Directory.Exists(custom) && !Directory.EnumerateFileSystemEntries(custom).Any() && files.Read().PresetFolder == custom,
            "Apply creates the selected directory and saves the path without leaving temporary files");
        files.SaveTone(Path.Combine(chooser.PresetFolder, "Custom.json"), tone, ir);
        chooser.Close();
        var offline = new AmpWindow(_ => throw new IOException("No audio driver"), files);
        offline.Show(); Pump();
        offline.OwnedWindows.Single().Close(); Pump();
        Click(offline, new(1005, 37));
        Check(FolderField(offline).Text == custom && offline.DefaultPresetFolder == files.Factory.Folder && File.Exists(Path.Combine(offline.PresetFolder, "Custom.json")),
            "the browsing folder persists without redirecting Save preset");
        var panel = offline.OwnedWindows.Single();
        var reset = panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DefaultPresets");
        Click(panel, reset.TranslatePoint(new Point(10, 10), panel)!.Value);
        Check(FolderField(offline).Text == files.Factory.Folder, "Default restores the Presets folder");
        Confirm(offline);
        offline.Close();
        Check(files.Read().PresetFolder == null && File.Exists(Path.Combine(custom, "Custom.json")) && File.Exists(presetFile),
            "reset preserves both preset locations and follows the user's Documents folder");
    }

    void VerifyMenusAndSave(string shipped, TestArtifacts output)
    {
        var view = new AmpWindow(_ => new MockAudio(), files);
        view.Show(); Pump();
        Check(view.CabinetPath == ir, "app restores the selected IR");
        Click(view, new(1005, 37));
        SelectBox(view, "Oversampling").SelectedIndex = 4;
        SelectBox(view, "Processing").SelectedIndex = 2;
        Confirm(view);
        MenuItem Expand(MenuItem item, string name)
        {
            item.IsSubMenuOpen = true; Pump();
            return item.Items.Cast<MenuItem>().Single(m => (string?)m.Header == name);
        }
        Click(view, new(875, 651));
        var folders = new ContextMenu();
        var irs = view.IrMenu();
        folders.Items.Add(irs);
        folders.Open(view); Pump();
        var installed = irs;
        foreach (var folder in Path.GetRelativePath(BundledCabinets.Root, Path.GetDirectoryName(shipped)!).Split(Path.DirectorySeparatorChar))
            installed = Expand(installed, folder);
        var item = Expand(installed, Path.GetFileNameWithoutExtension(shipped));
        item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent, item));
        folders.Close(); Pump();
        Check(view.CabinetPath == shipped, "IR menu selects a bundled cabinet directly from the distribution");
        folders.Open(view); Pump();
        var cabinet = Expand(Expand(Expand(irs, "User"), "On stage"), "Bass");
        cabinet.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent, cabinet));
        folders.Close(); Pump();
        Check(view.CabinetPath == ir, "nested IR menu loads uppercase WAV files");
        Click(view, new(160, 666));
        var selector = view.IrSelector!;
        var user = selector.Items.OfType<MenuItem>().Single(m => m.Header as string == "User");
        var stage = Expand(user, "On stage");
        Check(user.Icon != null && stage.Icon != null && Expand(stage, "Bass").Icon != null,
            "IR dropdown marks the active file through nested personal folders");
        selector.Close(); Pump();
        string added = Path.Combine(Path.GetDirectoryName(ir)!, "Second.WAV");
        File.Copy(ir, added);
        Click(view, new(160, 666));
        user = view.IrSelector!.Items.OfType<MenuItem>().Single(m => m.Header as string == "User");
        var second = Expand(Expand(user, "On stage"), "Second");
        var popup = TopLevel.GetTopLevel(second)!;
        Click(popup, second.TranslatePoint(new Point(65, 14), popup)!.Value);
        Check(view.CabinetPath == added, "new WAVs appear on reopening the IR selector without restarting");
        var local = CabinetLabel.From(added, default);
        Check(local.Name == "Second" && local.Source == "On stage", "IR display shows the folder and name without an extension");
        var bundled = CabinetLabel.From(shipped, default);
        Check(bundled.Source.Contains("8x10") && !bundled.Source.Contains(BundledCabinets.Root),
            "installed cabinets show a relative collection name");
        Click(view, new(644, 650));
        Check(view.CabinetPath == ir, "next personal IR wraps inside its folder");
        Click(view, new(595, 650));
        Check(view.CabinetPath == added, "previous personal IR follows the same order as the dropdown");
        File.Delete(added);
        view.OpenTone(presetFile);
        KeyPress(view, PhysicalKey.Digit3, RawInputModifiers.Control);
        Check(view.ActiveSettings == tone, "preset restores effects and cab bypass");
        Click(view, TunerTab);
        Click(view, new(697, 238));
        ChooseTuning(view, "6 · Standard");
        Click(view, new(440, 238));
        TuningName(view).Text = "Low Bb";
        SelectBox(view, "Pitch0").SelectedIndex = 22 - BassTuning.Lowest;
        Pump();
        if (output.SixStringEditor != null) { WaitForMeter(); view.OwnedWindows.Single().CaptureRenderedFrame()!.Save(output.SixStringEditor); }
        Confirm(view);
        Click(view, StompTab);
        Click(view, new(1060, 594));
        view.Close();
        var state = files.Read();
        Check(state.Reference == 443 && !state.Chromatic && state.Tuning == 2 && state.Sound == (tone with { Drive = false }) &&
            state.Input == "bass" && state.Outputs.SequenceEqual(new[] { "dac:playback_FL" }), "close flushes controls, routing and tuning to JSON");
    }

    void VerifyRestoredSession(AudioConfig pref)
    {
        var driver = new MockAudio();
        var restored = new AmpWindow(_ => driver, files);
        restored.Show(); Pump();
        Check(driver.Running && driver.Input == "bass" && driver.Sinks.SequenceEqual(["dac:playback_FL"]) &&
            !restored.OwnedWindows.Any(), "a saved route starts automatically without a dialog");
        Check(restored.Targets.Name == "Low Bb" && restored.Targets.Notes.SequenceEqual(new[] {22,28,33,38,43,48}), "custom tuning and active selection survive restart");
        Click(restored, TunerTab);
        ChooseTuning(restored, "Edit current tuning…");
        var editing = restored.OwnedWindows.Single();
        void RemoveTuning()
        {
            var delete = editing.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Delete…");
            Click(editing, delete.TranslatePoint(new Point(10, 10), editing)!.Value);
        }
        RemoveTuning();
        editing.OwnedWindows.Single().Close(); Pump();
        Check(restored.Targets.Name == "Low Bb", "cancel deletion keeps the tuning");
        RemoveTuning();
        Confirm(editing);
        Check(restored.Targets == BassTuning.Tunings[2], "deleting a custom tuning restores previous factory tuning");
        Click(restored, AmpTab);
        Check(restored.AudioSettings.Processing == ProcessingMode.MultiCore, "multicore preference restored from settings.json");
        var (_, renderFactor, rig) = PresetLibrary.ReadDocument(files.SettingsPath);
        Check(rig == pref.Analog && restored.AudioSettings.Analog == pref.Analog,
            "session and renderer retain component seed and voltages through changes to audio settings and patches");
        Check(renderFactor == 8 && restored.AudioSettings.Oversampling == 8, "session and offline renderer retain the global 8× choice across presets");
        File.Delete(presetFile);
        File.Delete(ir);
        KeyPress(restored, PhysicalKey.Digit3);
        Check(restored.ActiveSettings == tone && restored.CabinetPath == ir, "saved live slot uses cached settings and IR without files on recall");
        restored.Close();
    }

    void VerifyFallback()
    {
        var state = files.Read();
        var fallback = new AmpWindow(_ => new MockAudio(), files);
        fallback.Show(); Pump();
        Check(state.CustomTunings.Length == 0 && state.CustomTuning == null && fallback.Targets == BassTuning.Tunings[2], "deleted tuning stays removed after restart");
        Check(fallback.CabinetPath == null && fallback.ActiveSettings == state.Sound, "missing cabinet falls back without losing controls");
        fallback.Close();
        File.WriteAllText(files.SettingsPath, "{broken");
        var damaged = new AmpWindow(_ => new MockAudio(), files);
        damaged.Show(); Pump();
        damaged.OwnedWindows.Single().Close();
        Click(damaged, StompTab);
        Click(damaged, new(1060, 594));
        damaged.Close();
        Check(File.ReadAllText(files.SettingsPath) == "{broken", "invalid settings survive startup and close without being overwritten");
    }
}
