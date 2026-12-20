using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Freddie.Localization;

namespace Freddie.App;

class Program : Application
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Locale.Initialize();
            if (args.Length == 0)
                return AppBuilder.Configure<Program>().UsePlatformDetect()
                    .With(RackTheme.Fonts())
                    .With(new X11PlatformOptions { WmClass = "Freddie" })
                    .StartWithClassicDesktopLifetime(args);
            return Commands.Run(args);
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new RackTheme());
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new AmpWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
