using Avalonia.Controls;
using Avalonia.Interactivity;
using Freddie.App;
using static DesktopInput;
using static TestAssert;

static class FactoryPresetTests
{
    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("Freddie-presets-");
        try { Verify(new PresetLibrary(temp.FullName)); }
        finally { temp.Delete(true); }
    }

    static AmpWindow Launch(PresetLibrary files)
    {
        var window = new AmpWindow(_ => new MockAudio(), files);
        window.Show();
        Pump();
        CancelStartup(window);
        return window;
    }

    static void Menu(AmpWindow window, string name)
    {
        var item = window.BuildPresetMenu().Items.OfType<MenuItem>().Single(m => m.Header as string == name);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item));
        Pump();
    }

    static void Verify(PresetLibrary files)
    {
        files.Initialize();
        var factory = files.Factory;
        var originals = FactoryPresets.Originals;
        Check(Directory.GetFiles(factory.Folder, "*.json").Length == originals.Count && originals.Count == 7,
            "each factory sound has its own editable file");
        for (int i = 0; i < originals.Count; i++)
            Check(factory.Read(i).Tone.Sound == originals[i].Sound, $"installed {originals[i].Name}");

        string path = factory.FilePath(1);
        File.WriteAllText(path, """{"Gain":8.75}""");
        File.Delete(factory.FilePath(2));
        files.Initialize();
        Check(File.Exists(factory.FilePath(2)) && factory.Read(1).Tone.Sound.Gain == 8.75,
            "startup replaces missing files and keeps edits");
        var window = Launch(files);
        Click(window, new(780, 37));
        Check(window.ActiveSettings.Gain == 8.75, "next preset reads the edited file");
        window.SaveToneTo(path);
        window.Close();
        Check(files.Read().PresetSource == PresetSource.Factory, "saving to the factory file keeps the link");

        File.WriteAllText(path, """{"Gain":6.25}""");
        window = Launch(files);
        Check(window.ActiveSettings.Gain == 6.25, "an unmodified session follows edits made while closed");
        Click(window, new(460, 308));
        var edited = window.ActiveSettings;
        window.Close();
        File.WriteAllText(path, """{"Gain":3.25}""");
        window = Launch(files);
        Check(window.ActiveSettings == edited, "unsaved knob edits survive a restart");
        Menu(window, "Deep Pocket");
        Check(window.ActiveSettings.Gain == 3.25, "reselecting the preset reads the file again");

        string copy = Path.Combine(files.User, Path.GetFileName(path));
        window.SaveToneTo(copy);
        var personal = File.ReadAllText(copy);
        Menu(window, "Reset preset…");
        var choice = SelectBox(window, "FactoryPreset");
        Check(choice.SelectedIndex == -1, "a same-name personal copy is distinct from the factory preset");
        choice.SelectedIndex = 1;
        window.OwnedWindows.Single().Close(false);
        Pump();
        Check(factory.Read(1).Tone.Sound.Gain == 3.25, "cancelling reset leaves the file alone");

        window.OpenTone(path);
        File.WriteAllText(path, "{");
        File.WriteAllText(factory.FilePath(0), """{"Gain":7}""");
        Menu(window, "Reset preset…");
        Check(SelectBox(window, "FactoryPreset").SelectedIndex == 1, "reset defaults to the current factory sound");
        Confirm(window);
        Check(window.ActiveSettings == originals[1].Sound && factory.Read(1).Tone.Sound == originals[1].Sound,
            "reset repairs a malformed factory file and immediately loads the original");
        Check(File.ReadAllText(copy) == personal && factory.Read(0).Tone.Sound.Gain == 7,
            "reset leaves personal copies and other factory edits intact");
        window.Close();
    }
}
