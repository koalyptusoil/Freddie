using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Freddie.Localization;

namespace Freddie.App;

sealed class PresetFolderEditor : StackPanel
{
    readonly TextBox path = new() { Name = "PresetFolder", VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBlock message = new() { Foreground = Brushes.Salmon, TextWrapping = TextWrapping.Wrap, IsVisible = false };
    readonly string original;

    public PresetFolderEditor(Window owner, string current, string defaultPath)
    {
        original = current;
        path.Text = current;
        Spacing = 5;
        Children.Add(new TextBlock { Text = Locale.Get("settings.folder") });
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        var browse = new Button { Name = "BrowsePresets", Content = Locale.Get("settings.browse"), Margin = new Thickness(8, 0, 0, 0) };
        var reset = new Button { Name = "DefaultPresets", Content = Locale.Get("settings.default"), Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(browse, 1);
        Grid.SetColumn(reset, 2);
        row.Children.Add(path);
        row.Children.Add(browse);
        row.Children.Add(reset);
        Children.Add(row);
        Children.Add(message);
        ToolTip.SetTip(reset, defaultPath);
        reset.Click += (_, _) => path.Text = defaultPath;
        path.TextChanged += (_, _) => message.IsVisible = false;
        browse.Click += async (_, _) =>
        {
            try
            {
                var storage = owner.StorageProvider;
                using var start = await storage.TryGetFolderFromPathAsync(Directory.Exists(path.Text) ? path.Text! : defaultPath);
                var picked = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = Locale.Get("settings.chooseFolder"),
                    AllowMultiple = false,
                    SuggestedStartLocation = start
                });
                using var folder = picked.FirstOrDefault();
                if (folder != null)
                    path.Text = folder.TryGetLocalPath() ?? throw new IOException(Locale.Get("settings.localPath"));
            }
            catch (Exception e) { Warn(e.Message); }
        };
    }

    void Warn(string text)
    {
        message.Text = text;
        message.IsVisible = true;
    }

    public string? ValidatedPath()
    {
        if (path.Text == original) return original;
        try
        {
            if (string.IsNullOrWhiteSpace(path.Text) || !Path.IsPathFullyQualified(path.Text))
                throw new ArgumentException(Locale.Get("settings.fullPath"));
            string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Text));
            Directory.CreateDirectory(folder);
            // Test write access before changing the preference. Never touch an existing preset.
            using var probe = new FileStream(Path.Combine(folder, $".freddie-{Guid.NewGuid():N}.tmp"),
                FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return folder;
        }
        catch (Exception e) when (PresetLibrary.IsFileError(e)) { Warn(e.Message); return null; }
    }
}
