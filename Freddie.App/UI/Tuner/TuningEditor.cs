using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Freddie.Dsp;
using Freddie.Localization;
using static Freddie.App.DialogControls;

namespace Freddie.App;

sealed partial class AmpWindow
{
    internal ContextMenu? TuningMenu { get; private set; }

    void OpenTunings()
    {
        var menu = new ContextMenu
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            PlacementRect = new Rect(81, 217, 330, 46),
            MaxHeight = 420,
            MinWidth = 330
        };
        void Add(BassTuning target)
        {
            var row = new DockPanel { Width = 310 };
            var notes = new TextBlock
            {
                Text = target == BassTuning.Chromatic ? Locale.Get("tuning.singleString") :
                    string.Join("  ", target.Notes.Select(BassTuning.NoteName)),
                Foreground = Brushes.Silver, FontSize = 12, VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(notes, Dock.Right);
            row.Children.Add(notes);
            row.Children.Add(new TextBlock { Text = FactoryLabels.Tuning(target), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 10, 0) });
            var item = new MenuItem { Header = row, Tag = target };
            if (target == Targets) item.Icon = SelectionMark();
            item.Click += (_, _) => SelectTuning(target);
            menu.Items.Add(item);
        }
        menu.Items.Add(ActionItem(Locale.Get("tuning.create"), () => EditTuning(false)));
        if (customTuning != null) menu.Items.Add(ActionItem(Locale.Get("tuning.editCurrent"), () => EditTuning(true)));
        menu.Items.Add(new Separator());
        Add(BassTuning.Chromatic);
        foreach (var target in BassTuning.Tunings) Add(target);
        if (customTunings.Length > 0) menu.Items.Add(new Separator());
        foreach (var target in customTunings) Add(target);
        TuningMenu = menu;
        menu.Closed += (_, _) => TuningMenu = null;
        menu.Open(display);
    }

    enum TuningAction { Cancel, Save, Delete }

    async Task EditTuning(bool edit)
    {
        var original = Targets == BassTuning.Chromatic ? BassTuning.Tunings[tuningIndex] : Targets;
        var takenNames = TuningNotes.FactoryNames();
        takenNames.Add(BassTuning.Chromatic.Name);
        takenNames.Add(FactoryLabels.Tuning(BassTuning.Chromatic));
        takenNames.UnionWith(BassTuning.Tunings.Select(FactoryLabels.Tuning));
        foreach (var t in customTunings)
            if (!edit || t != original) takenNames.Add(t.Name);
        var (dialog, body) = Dialog(edit ? Locale.Get("tuning.edit") : Locale.Get("tuning.new"));
        var name = new TextBox
        {
            Name = "TuningName", Text = edit ? original.Name : "", MaxLength = 32,
            Watermark = Locale.Get("tuning.name"), Width = 340
        };
        var count = new ComboBox
        {
            Name = "StringCount", ItemsSource = new[] { Locale.Get("tuning.fourStrings"), Locale.Get("tuning.fiveStrings"), Locale.Get("tuning.sixStrings") },
            Width = 156, SelectedIndex = original.Notes.Length - 4
        };
        body.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, Children = { name, count }
        });
        body.Children.Add(Label(Locale.Get("tuning.order")));
        var row = new Grid { ColumnSpacing = 6, RowDefinitions = new RowDefinitions("Auto,Auto"), RowSpacing = 6 };
        body.Children.Add(row);
        var hint = Label("");
        body.Children.Add(hint);
        var save = ActionButton(edit ? Locale.Get("tuning.saveChanges") : Locale.Get("tuning.save"), () => dialog.Close(TuningAction.Save));
        var buttons = AddSettingsButtons(dialog, body, save);
        var choices = Enumerable.Range(BassTuning.Lowest, BassTuning.Highest - BassTuning.Lowest + 1)
            .Select(BassTuning.NoteName).ToArray();
        // Keep the middle four strings in place when adding a low fifth or high sixth.
        var slots = new[] { 23, 28, 33, 38, 43, 48 };
        int Start() => count.SelectedIndex == 0 ? 1 : 0;
        original.Notes.CopyTo(slots, Start());
        var boxes = slots.Select((note, i) => new ComboBox
        {
            Name = $"Pitch{i}", ItemsSource = choices, SelectedIndex = note - BassTuning.Lowest,
            HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 300
        }).ToArray();

        var frequencies = boxes.Select(_ => new TextBlock
        {
            Foreground = Brushes.Silver, FontSize = 12, Margin = new Thickness(5, 0, 0, 0)
        }).ToArray();

        BassTuning Draft() => new(name.Text?.Trim() ?? "", boxes.Skip(Start()).Take(count.SelectedIndex + 4)
            .Select(b => b.SelectedIndex + BassTuning.Lowest).ToArray());

        void Validate()
        {
            var draft = Draft();
            string? error = TuningNotes.Error(draft, takenNames);
            save.IsEnabled = error == null;
            for (int i = 0; i < draft.Notes.Length; i++)
                frequencies[Start() + i].Text = Locale.Format("tuner.hz", BassTuning.Hz(draft.Notes[i], concertA));
            hint.IsVisible = error != null && draft.Name.Length != 0;
            hint.Text = error;
            hint.Foreground = Brushes.SandyBrown;
        }

        void LayoutNotes()
        {
            row.Children.Clear();
            row.ColumnDefinitions.Clear();
            for (int i = 0; i < count.SelectedIndex + 4; i++)
            {
                row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                var box = boxes[Start() + i];
                Grid.SetColumn(box, i);
                row.Children.Add(box);
                var hz = frequencies[Start() + i];
                Grid.SetColumn(hz, i);
                Grid.SetRow(hz, 1);
                row.Children.Add(hz);
            }
            Validate();
        }
        foreach (var box in boxes) box.SelectionChanged += (_, _) => Validate();
        count.SelectionChanged += (_, _) => LayoutNotes();
        name.TextChanged += (_, _) => Validate();
        LayoutNotes();
        dialog.Opened += (_, _) => name.Focus();

        if (edit)
        {
            var remove = new Button { Content = Locale.Get("tuning.deleteMenu"), Foreground = Brushes.Salmon };
            buttons.Children.Insert(0, remove);
            remove.Click += async (_, _) =>
            {
                var (confirm, content) = Dialog(Locale.Get("tuning.confirmDelete"));
                content.Children.Add(Label(Locale.Format("tuning.remove", original.Name)));
                AddSettingsButtons(confirm, content, ActionButton(Locale.Get("action.delete"), () => confirm.Close(true)));
                if (await confirm.ShowDialog<bool>(dialog))
                    dialog.Close(TuningAction.Delete);
            };
        }

        var result = await dialog.ShowDialog<TuningAction>(this);
        if (closed || result == TuningAction.Cancel) return;
        if (result == TuningAction.Delete)
        {
            customTunings = customTunings.Where(t => t != original).ToArray();
            SelectTuning(FactoryTuning);
            return;
        }
        var saved = Draft();
        customTunings = edit ? customTunings.Select(t => t == original ? saved : t).ToArray() : [.. customTunings, saved];
        SelectTuning(saved);
    }
}
