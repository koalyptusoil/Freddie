using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// Positions are relative to the center of the shared DI slot.
sealed record DiChoice(string Key, string Hint, string Caption, int Offset, int Y, int Width, string[] Labels,
    Func<Settings, int> Index, Func<Settings, int, Settings> Set)
{
    public static DiChoice Model => PedalLayout.ModelSelector;

    public static DiChoice ForModels(IEnumerable<DiPedal> definitions)
    {
        var models = definitions.OrderBy(p => p.Model).ToArray();
        return new("di-model", Locale.Get("hint.diModel"), Locale.Get("di.model"), 0, 267, 372,
            models.Select(p => p.Name).ToArray(), s => Array.FindIndex(models, p => p.Model == s.Di),
            (s, i) => s with { Di = models[i].Model });
    }

    public string Label(Settings s) => Labels[Index(s)];
    public Rect Bounds(int x) => new(x + Offset - Width / 2, Y - 17, Width, 34);
}

sealed partial class AmpWindow
{
    internal ContextMenu? DiMenu { get; private set; }

    void OpenDiMenu(DiChoice choice, PedalLayout board)
    {
        // Place the interlocked keys on the rail above the pedal, clear of every dial.
        bool model = choice == DiChoice.Model;
        var menu = new ContextMenu
        {
            Classes = { "selector" },
            Placement = PlacementMode.Top,
            PlacementRect = board.ToRack(DiChoice.Model.Bounds(board.Di.X)),
            VerticalOffset = -6
        };
        for (int i = 0; i < choice.Labels.Length; i++)
        {
            int index = i;
            var item = new MenuItem { Header = choice.Labels[i], Classes = { "switch" }, Width = model ? 188 : 116 };
            if (i == choice.Index(sound)) item.Classes.Add("engaged");
            item.Click += (_, _) =>
            {
                sound = choice.Set(sound, index);
                hover = drag = null;
                hot = null;
                Draw();
            };
            menu.Items.Add(item);
        }
        DiMenu = menu;
        menu.Closed += (_, _) => DiMenu = null;
        menu.Open(display);
    }
}
