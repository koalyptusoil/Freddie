using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Freddie.App;
using Freddie.Dsp;

static class DesktopInput
{
    public static readonly Point TunerTab = new(357, 116);
    public static readonly Point StompTab = new(519, 116);
    public static readonly Point AmpTab = new(681, 116);
    public static readonly Point PostTab = new(843, 116);

    public static void Pump() => Dispatcher.UIThread.RunJobs();

    public static void CancelStartup(AmpWindow window)
    {
        window.OwnedWindows.Single().Close(false);
        Pump();
    }

    public static void StartLive(AmpWindow window)
    {
        Click(window, new(1105, 37));
        if (!window.OwnedWindows.Any()) return;
        SelectBox(window, "Instrument").SelectedIndex = 1;
        Confirm(window);
    }

    public static void Click(TopLevel window, Point at, MouseButton button = MouseButton.Left)
    {
        window.MouseMove(at);
        window.MouseDown(at, button);
        window.MouseUp(at, button);
        Pump();
    }

    public static void WaitForMeter()
    {
        using var wait = new CancellationTokenSource(150);
        Dispatcher.UIThread.MainLoop(wait.Token);
    }

    public static void KeyPress(Window owner, PhysicalKey key, RawInputModifiers mods = RawInputModifiers.None)
    {
        owner.KeyPressQwerty(key, mods);
        owner.KeyReleaseQwerty(key, mods);
        Pump();
    }

    public static void Confirm(Window owner)
    {
        Pump(); // let the dynamic buffer and internal-rate summary finish layout
        var dialog = owner.OwnedWindows.Single();
        var buttons = dialog.GetVisualDescendants().OfType<Button>();
        var button = buttons.FirstOrDefault(b => b.Name == "ApplySettings") ?? buttons.First(b => b.Content is string s && s != "Cancel");
        Click(dialog, button.TranslatePoint(new Point(12, 12), dialog)!.Value);
    }

    public static ComboBox SelectBox(Window owner, string name) =>
        owner.OwnedWindows.Single().GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == name);

    public static TextBox FolderField(Window owner) =>
        owner.OwnedWindows.Single().GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "PresetFolder");

    public static TextBox TuningName(Window owner) =>
        owner.OwnedWindows.Single().GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "TuningName");

    public static void ChooseTuning(AmpWindow owner, string label, string? menuPath = null)
    {
        Click(owner, new(200, 238));
        var dropdown = owner.TuningMenu!;
        TestAssert.Check(dropdown.IsOpen && dropdown.Items.OfType<MenuItem>().Count(m => m.Tag is BassTuning) >= 7, "tuning dropdown lists all factory tunings");
        var item = dropdown.Items.OfType<MenuItem>().Single(m => (m.Tag as BassTuning)?.Name == label || m.Header as string == label);
        var popup = TopLevel.GetTopLevel(dropdown)!;
        TestArtifacts.Capture(popup, menuPath);
        Click(popup, item.TranslatePoint(new Point(65, 14), popup)!.Value);
        TestAssert.Check(!dropdown.IsOpen, "tuning selection closes the dropdown");
    }

    public static SkiaSharp.SKColor Pixel(TopLevel owner, int x, int y, string? path = null)
    {
        using var frame = owner.CaptureRenderedFrame()!;
        if (path != null) frame.Save(path);
        using var stream = new MemoryStream();
        frame.Save(stream);
        using var bitmap = SkiaSharp.SKBitmap.Decode(stream.ToArray());
        return bitmap.GetPixel(x, y);
    }
}
