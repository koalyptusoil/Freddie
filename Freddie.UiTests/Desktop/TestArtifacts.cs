using Avalonia.Controls;
using Avalonia.Headless;

// Positional output paths are part of the existing screenshot runner's CLI.
// Keep their order here so individual tests can refer to each capture by name.
sealed class TestArtifacts(string[] paths)
{
    public string? Panel => paths.ElementAtOrDefault(0);
    public string? Tuner => paths.ElementAtOrDefault(1);
    public string? Pedals => paths.ElementAtOrDefault(2);
    public string? Settings => paths.ElementAtOrDefault(3);
    public string? Equalizer => paths.ElementAtOrDefault(4);
    public string? Tone => paths.ElementAtOrDefault(5);
    public string? Limiter => paths.ElementAtOrDefault(6);
    public string? EqLimiter => paths.ElementAtOrDefault(7);
    public string? HeldPatch => paths.ElementAtOrDefault(8);
    public string? Demo => paths.ElementAtOrDefault(9);
    public string? Wasapi => paths.ElementAtOrDefault(10);
    public string? Compressor => paths.ElementAtOrDefault(11);
    public string? Gate => paths.ElementAtOrDefault(12);
    public string? Drive => paths.ElementAtOrDefault(13);
    public string? Scaled => paths.ElementAtOrDefault(14);
    public string? FiveString => paths.ElementAtOrDefault(15);
    public string? SixString => paths.ElementAtOrDefault(16);
    public string? TuningEditor => paths.ElementAtOrDefault(17);
    public string? CustomTuning => paths.ElementAtOrDefault(18);
    public string? TuningMenu => paths.ElementAtOrDefault(19);
    public string? SixStringEditor => paths.ElementAtOrDefault(20);

    public string? Chromatic => paths.ElementAtOrDefault(21);

    public static void Capture(TopLevel window, string? path)
    {
        if (path != null) window.CaptureRenderedFrame()!.Save(path);
    }
}
