using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Freddie.App;
using Freddie.Audio;
using static DesktopInput;
using static TestAssert;

static class DevicePanelTests
{
    public static void VerifyWasapi(TestArtifacts output)
    {
        var windows = new MockAudio { Windows = true };
        AudioConfig? opened = null;
        var wasapi = new AmpWindow(cfg => { opened = cfg; return windows; });
        wasapi.Show(); Pump();
        Check((string?)SelectBox(wasapi, "WasapiMode").SelectedItem == "Shared", "Windows audio starts in Shared mode");
        SelectBox(wasapi, "Instrument").SelectedIndex = 1;
        SelectBox(wasapi, "BufferSize").SelectedIndex = 0;
        Pump();
        Check((string?)SelectBox(wasapi, "BufferSize").SelectedItem == "Lowest available", "WASAPI automatic low latency choice");
        if (output.Wasapi != null) wasapi.OwnedWindows.Single().CaptureRenderedFrame()!.Save(output.Wasapi);
        Confirm(wasapi);
        Check(windows.Running && opened == new AudioConfig(AudioConfig.Windows, 0, 48000), "live stream opens in automatic shared mode");
        Click(wasapi, new(1005, 37));
        SelectBox(wasapi, "WasapiMode").SelectedIndex = 1;
        Pump();
        Confirm(wasapi);
        Check(windows.Running && opened?.Mode == WasapiMode.Exclusive && windows.Input != null && windows.Sinks.Length == 2,
            "changing only the access mode restarts audio and preserves the route");
        Click(wasapi, new(1005, 37));
        SelectBox(wasapi, "WasapiMode").SelectedIndex = 0;
        SelectBox(wasapi, "BufferSize").SelectedIndex = 3;
        Pump();
        Confirm(wasapi);
        Check(opened == new AudioConfig(AudioConfig.Windows, 128, 48000), "shared mode also accepts a manual buffer request");
        Click(wasapi, new(1005, 37));
        SelectBox(wasapi, "Driver").SelectedIndex = 1;
        Check(!SelectBox(wasapi, "WasapiMode").IsEffectivelyVisible, "WASAPI mode stays hidden on ASIO");
        wasapi.OwnedWindows.Single().Close(false); Pump();
        wasapi.Close();
    }

    public static void VerifyLimiter(TestArtifacts output)
    {
        var monitor = new MockAudio();
        var meter = new AmpWindow(() => monitor);
        meter.Show(); Pump();
        SelectBox(meter, "Instrument").SelectedIndex = 1;
        Confirm(meter);
        foreach (var point in new Point[] { StompTab, new(140, 594), new(822, 594), AmpTab, new(1065, 388), new(65, 622) }) Click(meter, point);
        foreach (int x in new[] { 69, 1131 })
        {
            meter.MouseDown(new Point(x, 116), MouseButton.Left);
            meter.MouseMove(new Point(x, 66), RawInputModifiers.LeftMouseButton);
            meter.MouseUp(new Point(x, 66), MouseButton.Left);
        }
        meter.MouseMove(new Point(732, 70)); Pump();
        Check(meter.ActiveSettings.Input == 12 && meter.ActiveSettings.Output == 12, "input gain and output controls are independent of amp bypass");
        bool RedLamp(int x, int y, string? path = null)
        {
            var pixel = Pixel(meter, x, y, path);
            return pixel.Red > 220 && pixel.Green < 100;
        }
        monitor.Process(Enumerable.Repeat(.06f, 4096).ToArray());
        WaitForMeter();
        Check(!RedLamp(1088, 120), "near-full output leaves limiter indicator dark");
        var overload = Enumerable.Repeat(.125f, 4096).ToArray();
        monitor.Process(overload);
        WaitForMeter();
        Check(overload[^1] == 1 && RedLamp(1088, 120, output.Limiter), "output limiter lights the red stage on the main meter");
        Click(meter, PostTab);
        Check(RedLamp(1135, 287, output.EqLimiter), "post EQ meter shares the limiter indicator");
        monitor.Process(new float[48000]);
        WaitForMeter();
        Check(!RedLamp(1135, 287), "red stage clears after release");
        meter.Close();
    }

    public static void VerifyAsioSizes()
    {
        Check(PortAudioDevice.AsioSizes(64, 1024, 256, -1).SequenceEqual(new[] { 64, 128, 256, 512, 1024 }), "ASIO power-of-two buffer choices");
        Check(PortAudioDevice.AsioSizes(96, 288, 192, 96).SequenceEqual(new[] { 96, 192, 288 }), "ASIO stepped buffer choices");
        Check(PortAudioDevice.AsioSizes(128, 128, 128, 0).SequenceEqual(new[] { 128 }), "ASIO fixed buffer");
    }
}
