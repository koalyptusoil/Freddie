using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;

namespace Freddie.App;

sealed partial class RackTheme : Styles
{
    internal const string FontFolder = "avares://Freddie/Fonts";
    internal static FontManagerOptions Fonts() => new() { DefaultFamilyName = FontFolder + "#Liberation Sans" };

    public RackTheme() => AvaloniaXamlLoader.Load(this);
}
