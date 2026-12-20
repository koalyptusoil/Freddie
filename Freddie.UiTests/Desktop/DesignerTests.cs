using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Freddie.App;
using Freddie.Dsp;
using static DesktopInput;
using static TestAssert;

static class DesignerTests
{
    public static void Run()
    {
        var overhead = new CabinetTopView(SpeakerBox.SC10);
        var left = overhead.Place(new(), new(791, 477));
        var right = overhead.Place(new(), new(969, 605));
        Check(left is { Position: 0, Right: false, DistanceCm: 1 } &&
            right is { Position: 0, Right: true, DistanceCm: 60 },
            "overhead grille marks are the two driver centers and the floor clamps distance");
        var temp = Directory.CreateTempSubdirectory("Freddie-cabinets-");
        try { Exercise(new PresetLibrary(temp.FullName)); }
        finally { temp.Delete(true); }
    }

    static void Exercise(PresetLibrary files)
    {
        var driver = new MockAudio();
        var win = new AmpWindow(_ => driver, files);
        win.Show();
        Pump();
        CancelStartup(win);
        void Capture(string name)
        {
            if (Environment.GetEnvironmentVariable("FREDDIE_DESIGNER_PREVIEW") is { } folder)
                TestArtifacts.Capture(win, Path.Combine(folder, name + ".png"));
        }
        void Settle()
        {
            for (int i = 0; i < 25 && win.PendingCabinet; i++) WaitForMeter();
            Check(!win.PendingCabinet && win.OwnedWindows.Count == 0, "cabinet preview completes without a dialog");
        }
        void Choose(Point at, object value)
        {
            Click(win, at);
            var menu = win.DesignerMenu!;
            var item = menu.Items.OfType<MenuItem>().Single(i => Equals(i.Tag, value));
            var popup = TopLevel.GetTopLevel(menu)!;
            Click(popup, item.TranslatePoint(new(50, 12), popup)!.Value);
        }
        Capture("amp");
        var stock = win.ActiveImpulse;
        Click(win, new(644, 650));
        Check(win.CabinetPath != null && win.CabinetPath.StartsWith(BundledCabinets.Root) &&
            !win.ActiveImpulse.SequenceEqual(stock), "next cabinet auditions a different installed IR from Studio");
        Click(win, new(595, 650));
        Check(win.CabinetPath == null && win.ActiveImpulse.SequenceEqual(stock),
            "previous cabinet returns to built-in Studio");
        Click(win, new(595, 650));
        Check(win.CabinetPath != null, "previous cabinet wraps from Studio to the last installed IR");
        Click(win, new(644, 650));
        string old = Path.Combine(BundledCabinets.Factory, "Studio 4x10.wav");
        Click(win, new(270, 666));
        var selector = win.IrSelector!;
        var choices = selector.Items.OfType<MenuItem>().ToArray();
        Check(selector.IsOpen && choices[0].Header as string == "Factory" &&
            choices.Any(m => m.Header as string == "Bass Cabinets") && choices.Any(m => m.Header as string == "User") &&
            choices.Single(m => m.Header as string == "Studio 4×10").Icon != null,
            "cabinet name opens the factory-first IR dropdown with built-in Studio selected");
        choices[0].IsSubMenuOpen = true;
        Pump();
        var studio = choices[0].Items.OfType<MenuItem>().Single(m => m.Header as string == "Studio 4x10");
        var submenu = TopLevel.GetTopLevel(studio)!;
        Click(submenu, studio.TranslatePoint(new(65, 14), submenu)!.Value);
        Check(win.IrSelector == null && win.CabinetPath == old && win.ActiveSettings.Cab,
            "choosing a factory WAV closes the selector and loads it directly");
        var original = win.ActiveImpulse;
        Click(win, new(750, 627));
        Settle();
        Check(win.DesignerOpen && win.ActiveSettings.Designer.Enabled && !win.Advanced &&
            !original.SequenceEqual(win.ActiveImpulse), "Designer opens on mic placement and activates the new cabinet");
        Capture("designer");
        Choose(new(300, 276), SpeakerBox.Kappalite);
        Choose(new(756, 275), Microphone.RE20);
        Choose(new(1042, 275), Microphone.SM57);
        Check(win.ActiveSettings.Design is { Dual: true, Box: SpeakerBox.Kappalite, A.Mic: Microphone.RE20, B.Mic: Microphone.SM57 },
            "cabinet and independent mic selectors work");
        var beforeDrag = win.ActiveSettings.Design;
        win.MouseDown(new CabinetTopView(SpeakerBox.Kappalite).Marker(beforeDrag.B) + new Vector(-10, 39), MouseButton.Left);
        Check(win.ActiveSettings.Design == beforeDrag, "grabbing the microphone body leaves the capsule in place");
        for (int i = 0; i < 10; i++) win.MouseMove(new(880 - 13 * i, 520 + 10 * i));
        win.MouseUp(new(763, 610), MouseButton.Left);
        Pump();
        Settle();
        var design = win.ActiveSettings.Design;
        Check(design.B.Position < -.6 && design.B.DistanceCm > 9 && design.A == new MicPlacement(Microphone.RE20)
            && win.ActiveImpulse.SequenceEqual(DesignerSources.Load(win.ActiveSettings, null, 48000)),
            "fast two-axis drag changes only B and publishes the final sound");
        Capture("pair");
        Click(win, new(1115, 202));
        Check(win.Advanced, "mic settings live behind the gear");
        foreach (var dial in DesignerLayout.Dials(true))
        {
            var before = dial.Get(win.ActiveSettings);
            win.MouseWheel(new(dial.X, dial.Y), new Vector(0, 1), RawInputModifiers.None);
            Pump();
            Check(dial.Get(win.ActiveSettings) > before && MidiTarget.All.ContainsKey(dial.Id), $"{dial.Id} knob and MIDI mapping");
        }
        Click(win, new(1053, 663));
        Click(win, new(774, 663));
        Click(win, new(886, 663));
        Settle();
        Capture("controls");
        KeyPress(win, PhysicalKey.Escape);
        Check(win.DesignerOpen && !win.Advanced && win.ActiveSettings.Design is { Wall: StudioWall.Wood, Align: false, Invert: true },
            "Escape returns to mic placement without losing advanced settings");
        Click(win, new(98, 199));
        Check(!win.DesignerOpen && win.ActiveSettings.Designer.Enabled, "return to amp keeps the cabinet audible");
        var designed = win.ActiveSettings;
        var label = CabinetLabel.From(old, designed.Designer);
        Check(label.Name == DesignerLayout.BoxName(SpeakerBox.Kappalite) &&
            label.Source.Contains("RE20") && label.Source.Contains("SM57"),
            "designer summary identifies both active mics instead of the saved WAV");
        Click(win, new(595, 650));
        Settle();
        Check(win.ActiveSettings.Design is { Enabled: true, Box: SpeakerBox.SC10 } && win.CabinetPath == old,
            "cabinet arrows stay in Designer mode without changing the saved IR");
        Click(win, new(644, 650));
        Settle();
        Check(win.ActiveSettings == designed, "returning to a compatible design preserves mic settings");
        var wave = win.ActiveImpulse;
        var path = Path.Combine(files.User, "Studio.json");
        files.SaveTone(path, designed, old);
        KeyPress(win, PhysicalKey.Digit1, RawInputModifiers.Control);
        Click(win, new(750, 627));
        Click(win, new(845, 201));
        Check(!win.DesignerOpen && !win.ActiveSettings.Designer.Enabled && win.ActiveImpulse.SequenceEqual(original),
            "IR loader restores previous WAV");
        Click(win, new(750, 627));
        Click(win, new(777, 522));
        KeyPress(win, PhysicalKey.Digit1);
        WaitForMeter();
        Check(win.ActiveSlot == 1 && win.ActiveSettings == designed && ReferenceEquals(wave, win.ActiveImpulse),
            "pending render cannot replace cached live patch");
        Click(win, new(912, 567));
        Click(win, new(98, 199));
        Click(win, new(520, 664));
        var factory = win.IrSelector!.Items.OfType<MenuItem>().First();
        factory.IsSubMenuOpen = true;
        Pump();
        studio = factory.Items.OfType<MenuItem>().Single(m => m.Header as string == "Studio 4x10");
        Check(studio.Icon == null, "designer does not mark the previously loaded IR as active");
        submenu = TopLevel.GetTopLevel(studio)!;
        Click(submenu, studio.TranslatePoint(new(65, 14), submenu)!.Value);
        WaitForMeter();
        Check(!win.ActiveSettings.Designer.Enabled && original.SequenceEqual(win.ActiveImpulse), "IR selection cancels a stale preview");
        win.OpenTone(path);
        Settle();
        var recalled = win.ActiveSettings;
        Check(recalled == PresetLibrary.ReadTone(path).Sound && recalled.Designer.Enabled, "saved mic pair restores");
        win.Close();
        Pump();
        win = new AmpWindow(_ => driver, files);
        win.Show();
        Pump();
        CancelStartup(win);
        Settle();
        Check(win.ActiveSettings == recalled && win.ActiveImpulse.SequenceEqual(DesignerSources.Load(recalled, null, 48000)),
            "reopening restores compiled cabinet and both positions");
        StartLive(win);
        var samples = driver.Pull();
        Check(samples.All(float.IsFinite) && samples.Max(Math.Abs) > .001, "designer processes live input");
        KeyPress(win, PhysicalKey.Digit1);
        Check(win.ActiveSlot == 1 && driver.Running, "designer live slot survives restart");
        win.Close();
    }
}
