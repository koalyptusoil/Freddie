using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Freddie.Localization;
using static Freddie.App.DialogControls;

namespace Freddie.App;

sealed partial class AmpWindow
{
    (Window, StackPanel) Dialog(string title) => Dialog(title, out _);

    (Window, StackPanel) Dialog(string title, out TextBlock caption)
    {
        var body = new StackPanel { Margin = new Thickness(26), Spacing = 12 };
        body.Children.Add(new Border
        {
            Classes = { "caption" },
            Child = caption = new TextBlock
            {
                Text = title.ToUpperInvariant(), FontSize = 16, FontWeight = FontWeight.Bold,
                LetterSpacing = 1.4, TextWrapping = TextWrapping.Wrap
            }
        });
        return (new Window
        {
            Title = Locale.Get("window.product"),
            Icon = this.Icon,
            Width = 560,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            Content = new Border { Background = art.Brushing, Child = body },
            RequestedThemeVariant = ThemeVariant.Dark,
            Classes = { "console" }
        }, body);
    }

    async Task Error(Exception e)
    {
        var (dialog, body) = Dialog(Locale.Get("window.error"));
        body.Children.Add(Label(e is DllNotFoundException ? Locale.Get("window.jack") : e.Message));
        body.Children.Add(ActionButton(Locale.Get("action.close"), dialog.Close));
        await dialog.ShowDialog(this);
    }
}

static class DialogControls
{
    public static TextBlock Label(string value) => new() { Text = value, TextWrapping = TextWrapping.Wrap };

    public static Button ActionButton(string text, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(20, 9),
            Classes = { "primary" }
        };
        button.Click += (_, _) => onClick();
        return button;
    }
}
