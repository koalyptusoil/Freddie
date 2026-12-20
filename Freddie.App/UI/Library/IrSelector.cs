using Avalonia;
using Avalonia.Controls;
using Freddie.Localization;

namespace Freddie.App;

sealed partial class AmpWindow
{
    internal ContextMenu? IrSelector { get; private set; }

    void OpenIrSelector()
    {
        var field = Hit.IrSelector;
        var menu = new ContextMenu
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            PlacementRect = new Rect(field.X, field.Y, field.Width, field.Height),
            MinWidth = field.Width,
            MaxHeight = 420
        };
        foreach (var item in FolderItems(BundledCabinets.Root, true, library?.IRs))
            menu.Items.Add(item);
        menu.Items.Add(new Separator());
        menu.Items.Add(CabinetItem(Locale.Get("cabinet.studio"), null));
        IrSelector = menu;
        menu.Closed += (_, _) => IrSelector = null;
        menu.Open(display);
    }

    bool SelectedIrIn(string folder)
    {
        if (sound.Designer.Enabled || irPath == null) return false;
        var relative = Path.GetRelativePath(folder, irPath);
        return !Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    MenuItem CabinetItem(string title, string? path)
    {
        var item = ActionItem(title, () =>
        {
            if (held == null) { LoadCabinet(path); Draw(); }
            return Task.CompletedTask;
        });
        if (!sound.Designer.Enabled && (irPath == path ||
            (path != null && irPath != null && PresetLibrary.SamePath(irPath, path))))
            item.Icon = SelectionMark();
        return item;
    }
}
