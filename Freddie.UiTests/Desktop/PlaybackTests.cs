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

sealed class PlaybackTests(DesktopRig rig, TestArtifacts output)
{
    readonly AmpWindow win = rig.Window;
    readonly MockAudio audio = rig.Audio;

    public float[] Run()
    {
        win.Show();
        Check(win.Icon != null, "Freddie window has an application icon");
        Pump();
        Check(!audio.Running && SelectBox(win, "Instrument").SelectedIndex == 0 &&
            win.OwnedWindows.Single().GetVisualDescendants().OfType<Button>().Any(b => b.Content as string == "Start"),
            "first launch opens input selection with a Start button");
        CancelStartup(win);
        Check(!audio.Running && !win.OwnedWindows.Any(), "cancelling startup leaves the amp stopped");
        TestArtifacts.Capture(win, output.Panel);
        var initialTone = win.ActiveSettings;
        Check(win.View == RigView.AmpCab, "amp and cabinet open together by default");
        VerifyPedalsAndNavigation(initialTone);
        VerifyFaceplate(initialTone);
        ConfigureAudio();
        return VerifyLivePatches(initialTone);
    }

    void VerifyPedalsAndNavigation(Settings initialTone)
    {
        Click(win, StompTab);
        Check(win.View == RigView.Stompboxes, "open the pedalboard");
        Check(PedalLayout.For(win.ActiveSettings.Di).Units.OrderBy(p => p.X).Select(p => p.Pedal.Key).SequenceEqual(["gate", "stomp", "comp", "drive"]),
            "pedal faces follow the audio path from input gate through BDI, compressor and drive");
        Click(win, new(140, 594));
        Check(win.ActiveSettings == (initialTone with { Gate = false }), "leftmost switch bypasses only the input gate");
        Click(win, new(140, 594));
        foreach (var knob in PedalLayout.For(win.ActiveSettings.Di).Dials)
        {
            var at = new Point(knob.X, knob.Y);
            win.MouseWheel(at, new Vector(0, 1), RawInputModifiers.None);
            Pump();
            Check(knob.Get(win.ActiveSettings) > knob.Get(initialTone), $"pedalboard {knob.Id} {knob.Label} edits its own parameter");
            win.MouseWheel(at, new Vector(0, -1), RawInputModifiers.None);
        }
        Click(win, new(420, 37));
        Click(win, new(780, 37));
        Click(win, new(460, 308));
        win.MouseWheel(new Point(1025, 651), new Vector(0, 1), RawInputModifiers.None);
        Check(win.ActiveSettings == initialTone, "hidden amp and cabinet controls ignore clicks and scrolling");
        KeyPress(win, PhysicalKey.T);
        Check(win.View == RigView.Tuner, "T opens the tuner from the pedalboard");
        KeyPress(win, PhysicalKey.T);
        Check(win.View == RigView.Stompboxes, "T returns to the previous view");
        KeyPress(win, PhysicalKey.E);
        Check(win.View == RigView.Post, "E shows the post EQ");
        win.MouseWheel(new Point(69, 116), new Vector(0, 1), RawInputModifiers.None);
        Check(win.ActiveSettings.Input > 0 && !win.ActiveSettings.Eq.Enabled, "global input remains editable above the EQ");
        Click(win, new(420, 37));
        Click(win, new(780, 37));
        KeyPress(win, PhysicalKey.S);
        Check(win.View == RigView.Stompboxes, "S shows stompboxes");
        KeyPress(win, PhysicalKey.A);
        Check(win.View == RigView.AmpCab && win.ActiveSettings == initialTone, "A returns to amp and cab without changing sound");
    }

    void VerifyFaceplate(Settings initialTone)
    {
        win.MouseWheel(new Point(1025, 651), new Vector(0, -1), RawInputModifiers.None);
        Pump();
        Check(win.ActiveSettings.Mix < 1, "cabinet mix is editable on the amp page");
        win.MouseWheel(new Point(1025, 651), new Vector(0, 1), RawInputModifiers.None);
        Pump();
        Click(win, new(460, 308));
        Click(win, new(728, 308));
        Check(win.ActiveSettings == (initialTone with { Bright = true, Deep = true }), "faceplate push buttons toggle Bright and Deep");
        Click(win, new(460, 308));
        Click(win, new(728, 308));
        foreach (var dial in Dial.Amp)
        {
            var point = new Point(dial.X, dial.Y + PanelArt.AmpOffset);
            win.MouseWheel(point, new Vector(0, 1), RawInputModifiers.None);
            Pump();
            Check(dial.Get(win.ActiveSettings) > dial.Get(initialTone), $"faceplate {dial.Label} responds at its new position");
            win.MouseWheel(point, new Vector(0, -1), RawInputModifiers.None);
            Pump();
        }
        Click(win, new(420, 37));
        Click(win, new(780, 37));
        Check(win.ActiveSettings == initialTone, "factory recall resets the faceplate");
        Click(win, new(138, 388));
        Check(win.OwnedWindows.Any(), "input jack opens audio settings");
        Check(win.OwnedWindows.Single().Icon == win.Icon, "settings shares the Freddie icon");
        win.OwnedWindows.Single().Close(false); Pump();
        Click(win, new(195, 780));
        Click(win, new(780, 37));
        Click(win, new(780, 37));
        Click(win, new(780, 37));
        KeyPress(win, PhysicalKey.Digit2, RawInputModifiers.Control);
        KeyPress(win, PhysicalKey.Digit1);
        Check(win.ActiveSlot == 1 && !win.ActiveSettings.Drive, "click to store, Ctrl+2 to assign and 1 to recall");
    }

    void ConfigureAudio()
    {
        bool HasLabel(string label) => win.OwnedWindows.Single().GetVisualDescendants()
            .OfType<TextBlock>().Any(block => block.Text == label);
        Click(win, new(1005, 37));
        Check(HasLabel("Output 2") && HasLabel("Latency —   ·   4× DSP at 192 kHz"),
            "settings show plain channel labels and no invented latency while stopped");
        Check(FolderField(win).Text == Path.Combine(PresetLibrary.Default.Root, "Presets"),
            "initial preset directory is Freddie Data/Presets in Documents");
        if (output.Settings != null) win.OwnedWindows.Single().CaptureRenderedFrame()!.Save(output.Settings);
        Check((string?)SelectBox(win, "Processing").SelectedItem == "Auto", "automatic patch processing by default");
        Check((string?)SelectBox(win, "Oversampling").SelectedItem == "Auto", "audio settings default to automatic oversampling");
        SelectBox(win, "BufferSize").SelectedIndex = 4;
        Confirm(win);
        Check(win.AudioSettings.Frames == 256 && !audio.Running, "GUI stores 256 frames while stopped");
        StartLive(win);
        Check(audio.Running && audio.Input == "bass" && audio.Sinks.Length == 2, "live with selected input and outputs");
        Check(audio.BufferSize == 256, "next stream receives selected buffer size");
        int beforeCancel = rig.Opens;
        Click(win, new(915, 39));
        audio.Latency = new(.003, .005);
        WaitForMeter();
        Check(HasLabel("Latency 8.00 ms   ·   4× DSP at 192 kHz"),
            "the expanded Settings button shows live latency changes without reopening");
        audio.Latency = default;
        SelectBox(win, "BufferSize").SelectedIndex = 6;
        SelectBox(win, "Processing").SelectedIndex = 2;
        SelectBox(win, "Oversampling").SelectedIndex = 4;
        FolderField(win).Text = Path.GetTempPath();
        win.OwnedWindows.Single().Close(false); Pump();
        Check(audio.Running && rig.Opens == beforeCancel && win.AudioSettings.Processing == ProcessingMode.Auto && win.AudioSettings.Oversampling == 0 && win.AudioSettings.Frames == 256 && win.PresetFolder == PresetLibrary.Default.Factory.Folder,
            "cancelling preserves the active stream and preset directory");
        Click(win, new(1005, 37));
        FolderField(win).Text = Path.GetTempPath();
        Confirm(win);
        Check(audio.Running && rig.Opens == beforeCancel && PresetLibrary.SamePath(win.PresetFolder, Path.GetTempPath()),
            "changing only the preset folder keeps the active stream running");
        Click(win, new(1005, 37));
        SelectBox(win, "BufferSize").SelectedIndex = 2;
        Confirm(win);
        Check(audio.Running && audio.BufferSize == 64 && rig.Opens == beforeCancel + 1, "applying 64 samples restarts live monitoring");
        Click(win, new(1005, 37));
        SelectBox(win, "BufferSize").SelectedIndex = 0;
        Confirm(win);
        Check(audio.Running && win.AudioSettings.Frames == 0 && audio.BufferSize == 512, "driver default applies");
        int beforeQuality = rig.Opens;
        Click(win, new(1005, 37));
        SelectBox(win, "Oversampling").SelectedIndex = 2;
        Confirm(win);
        Check(win.AudioSettings.Oversampling == 2 && rig.Opens == beforeQuality + 1 && audio.Running && win.ActiveSlot == 1,
            "changing the factor alone restarts audio and keeps the active patch");
        Click(win, new(1005, 37));
        SelectBox(win, "Oversampling").SelectedIndex = 0;
        Confirm(win);
        int beforeMode = rig.Opens;
        Click(win, new(1005, 37));
        SelectBox(win, "Processing").SelectedIndex = 1;
        Confirm(win);
        Check(win.AudioSettings.Processing == ProcessingMode.SingleThread && audio.Running && rig.Opens == beforeMode + 1 && win.ActiveSlot == 1,
            "switching to single-thread processing restarts audio with the same patch");
    }

    float[] VerifyLivePatches(Settings initialTone)
    {
        int openCount = rig.Opens;
        Click(win, StompTab);
        Click(win, PostTab);
        Click(win, AmpTab);
        Click(win, StompTab);
        Check(audio.Running && rig.Opens == openCount && win.ActiveSlot == 1 && win.ActiveSettings == initialTone, "view changes preserve the patch and live stream");
        Click(win, new(1060, 594));
        Check(win.ActiveSettings.Drive, "drive footswitch toggles the effect");
        var edited = win.ActiveSettings;
        win.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None); Pump();
        Check(win.ActiveSlot == 2 && win.ActiveSettings == FactoryPresets.Originals[3].Sound && audio.Running, "space holds slot 2");
        Click(win, AmpTab);
        Check(win.View == RigView.AmpCab && win.ActiveSlot == 2, "switch views during a held patch");
        for (int i = 0; i < 8; i++) audio.Process(new float[audio.BufferSize]);
        WaitForMeter(); Pump();
        TestArtifacts.Capture(win, output.HeldPatch);
        win.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None); Pump();
        Check(win.ActiveSlot == 1 && win.ActiveSettings == edited && audio.Running, "key release restores the exact edited patch");
        Click(win, StompTab);
        Click(win, new(1060, 594));
        win.KeyPressQwerty(PhysicalKey.Digit2, RawInputModifiers.Shift); Pump();
        Check(win.ActiveSlot == 2, "shift-number momentary recall");
        win.KeyReleaseQwerty(PhysicalKey.Digit2, RawInputModifiers.None); Pump();
        Check(win.ActiveSlot == 1 && audio.Running, "momentary return works after releasing Shift first");
        var clean = audio.Pull();
        Check(clean.Any(v => Math.Abs(v) > .001), "audible loop");
        return clean;
    }
}
