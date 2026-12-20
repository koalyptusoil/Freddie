using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Freddie.Localization;
using static Freddie.App.DialogControls;

namespace Freddie.App;

sealed partial class AmpWindow
{
    async Task<string?> Pick(string title, string glob, string? directory)
    {
        using var folder = directory == null ? null : await StorageProvider.TryGetFolderFromPathAsync(directory);
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = folder,
            FileTypeFilter = [new FilePickerFileType(glob) { Patterns = [glob] }]
        });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }

    async Task SaveTone()
    {
        Directory.CreateDirectory(DefaultPresetFolder);
        using var folder = await StorageProvider.TryGetFolderFromPathAsync(DefaultPresetFolder)
            ?? throw new IOException(Locale.Format("library.unavailable", DefaultPresetFolder));
        using var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Locale.Get("library.saveTitle"),
            DefaultExtension = "json",
            SuggestedStartLocation = folder,
            SuggestedFileName = Path.GetFileName(selectedPreset.Name) + ".json",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(Locale.Get("library.json")) { Patterns = ["*.json"] }]
        });
        if (file?.TryGetLocalPath() is not { } path) return;
        SaveToneTo(path);
    }

    static PathIcon SelectionMark() => new()
    {
        Data = Geometry.Parse("M 0,6 L 2,4 L 5,7 L 12,0 L 14,2 L 5,11 Z"),
        Foreground = Brushes.Orange, Width = 13, Height = 11
    };

    MenuItem ActionItem(string title, Func<Task> action)
    {
        var item = new MenuItem { Header = title };
        item.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception e) { await Error(e); }
        };
        return item;
    }

    internal MenuItem IrMenu() => FolderMenu(Locale.Get("library.impulses"), BundledCabinets.Root, true, library?.IRs);

    // Read a single level when opened, so large collections and new files
    // never require a startup scan or any work on the audio thread.
    MenuItem FolderMenu(string title, string directory, bool impulses, string? personal = null)
    {
        var menu = new MenuItem { Header = title };
        menu.Items.Add(new MenuItem { Header = Locale.Get("library.loading"), IsEnabled = false });
        menu.SubmenuOpened += (_, e) =>
        {
            if (e.Source != menu) return;
            var items = FolderItems(directory, impulses, personal);
            menu.Items.Clear();
            foreach (var item in items) menu.Items.Add(item);
        };
        return menu;
    }

    static bool IsWave(FileSystemInfo file) =>
        file.Extension.Equals(".wav", StringComparison.OrdinalIgnoreCase);

    static IOrderedEnumerable<FileSystemInfo> LibraryEntries(string path) =>
        new DirectoryInfo(path).EnumerateFileSystemInfos()
            .Where(f => !f.Name.StartsWith('.'))
            .OrderBy(f => f is not DirectoryInfo)
            .ThenByDescending(f => f.FullName == BundledCabinets.Factory)
            .ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase);

    List<MenuItem> FolderItems(string directory, bool impulses, string? personal)
    {
        var items = new List<MenuItem>();
        void AddFolder(string path, bool isPersonal)
        {
            foreach (var entry in LibraryEntries(path))
            {
                if (!impulses && library != null && (PresetLibrary.SamePath(entry.FullName, library.SettingsPath)
                    || PresetLibrary.SamePath(entry.FullName, library.IRs)
                    || PresetLibrary.SamePath(entry.FullName, library.Factory.Folder)
                    || library.Factory.IndexOfFile(entry.FullName) >= 0)) continue;
                if (entry is DirectoryInfo)
                {
                    string label = isPersonal && Directory.Exists(Path.Combine(directory, entry.Name))
                        ? Locale.Format("library.personal", entry.Name) : entry.Name;
                    var folder = FolderMenu(label, entry.FullName, impulses);
                    if (impulses && SelectedIrIn(entry.FullName)) folder.Icon = SelectionMark();
                    items.Add(folder);
                }
                else if (impulses ? IsWave(entry) : entry.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
                {
                    string name = Path.GetFileNameWithoutExtension(entry.Name);
                    items.Add(impulses ? CabinetItem(name, entry.FullName) : ActionItem(name, () =>
                    {
                        OpenTone(entry.FullName);
                        return Task.CompletedTask;
                    }));
                }
            }
        }
        void TryAdd(string path, bool isPersonal)
        {
            try { AddFolder(path, isPersonal); }
            catch (Exception ex) when (PresetLibrary.IsFileError(ex))
            { items.Add(new MenuItem { Header = Locale.Get("library.folderUnavailable"), IsEnabled = false }); }
        }
        TryAdd(directory, false);
        if (personal != null) TryAdd(personal, true);
        if (!impulses && library != null && PresetLibrary.SamePath(directory, library.Factory.Folder))
            items.Add(FolderMenu(Locale.Get("library.olderPresets"), library.Root, false));
        if (items.Count == 0) items.Add(new MenuItem { Header = impulses ? Locale.Get("library.noWaves") : Locale.Get("library.noPresets"), IsEnabled = false });
        return items;
    }

    async Task ResetPreset()
    {
        if (library == null) return;
        var (dialog, body) = Dialog(Locale.Get("library.resetTitle"));
        var choice = new ComboBox
        {
            Name = "FactoryPreset",
            ItemsSource = Enumerable.Range(0, FactoryPresets.Originals.Count).Select(FactoryLabels.Preset).ToArray(),
            SelectedIndex = selectedPreset.FactoryIndex,
            PlaceholderText = Locale.Get("library.chooseFactory"),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
        };
        body.Children.Add(choice);
        var warning = Label("");
        body.Children.Add(warning);
        var reset = ActionButton(Locale.Get("library.resetTitle"), () => dialog.Close(true));
        AddSettingsButtons(dialog, body, reset);
        void Describe()
        {
            reset.IsEnabled = choice.SelectedIndex >= 0;
            warning.Text = reset.IsEnabled
                ? Locale.Format("library.resetWarning", library.Factory.FilePath(choice.SelectedIndex)) : "";
        }
        choice.SelectionChanged += (_, _) => Describe();
        Describe();
        if (!await dialog.ShowDialog<bool>(this) || closed) return;
        library.Factory.Reset(choice.SelectedIndex);
        Select(choice.SelectedIndex);
    }

    internal ContextMenu BuildPresetMenu()
    {
        var menu = new ContextMenu();
        for (int i = 0; i < FactoryPresets.Originals.Count; i++)
        {
            int index = i;
            var item = ActionItem(FactoryLabels.Preset(i), () => { Select(index); return Task.CompletedTask; });
            if (selectedPreset.FactoryIndex == i) item.Icon = SelectionMark();
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(IrMenu());
        if (library != null)
        {
            menu.Items.Add(FolderMenu(Locale.Get("library.userPresets"), DefaultPresetFolder, false));
            if (customPresetFolder != null)
                menu.Items.Add(FolderMenu(Locale.Get("library.additionalPresets"), PresetFolder, false));
            menu.Items.Add(ActionItem(Locale.Get("library.showFolder"), async () =>
            {
                if (!await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(DefaultPresetFolder)))
                    throw new IOException(Locale.Format("library.openManually", DefaultPresetFolder));
            }));
            menu.Items.Add(ActionItem(Locale.Get("library.showLibrary"), async () =>
            {
                if (!await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(library.Root)))
                    throw new IOException(Locale.Format("library.openManually", library.Root));
            }));
        }
        menu.Items.Add(ActionItem(Locale.Get("library.open"), async () =>
        {
            if (await Pick(Locale.Get("library.openTitle"), "*.json", PresetFolder) is { } path) OpenTone(path);
        }));
        menu.Items.Add(ActionItem(Locale.Get("library.save"), SaveTone));
        if (library != null) menu.Items.Add(ActionItem(Locale.Get("library.reset"), ResetPreset));
        return menu;
    }
}
