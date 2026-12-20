using Freddie.App;
using Freddie.Audio;
using static TestAssert;

static class AudioRoutingTests
{
    public static void Run()
    {
        var jack = new AudioProfile(AudioConfig.PipeWire, [],
            ["monitor", "bass:playback_FL", "bass:playback_FR"], []);
        Check(AudioRouting.Outputs(jack, [], routingChosen: false) == ("bass:playback_FL", "bass:playback_FR") &&
              AudioRouting.Outputs(jack, [], routingChosen: true) == (null, null) &&
              AudioRouting.Outputs(jack, ["monitor"], routingChosen: true) == ("monitor", null),
            "PipeWire suggests a stereo pair only before an explicit routing decision");

        var windows = new AudioProfile(AudioConfig.Windows, ["Bass"], ["A", "B"], [],
            InputRates: [44100], OutputRates: [48000, 96000]);
        var ports = new Ports(48000, 128, [windows]);
        var saved = new AudioSelection(new(AudioConfig.Windows, 0, 48000), "Bass", ["A", "B"], "");
        Check(AudioRouting.CanResume(ports, saved) &&
              !AudioRouting.CanResume(ports, saved with { Input = null }) &&
              !AudioRouting.CanResume(ports, saved with { Outputs = [] }) &&
              !AudioRouting.CanResume(ports, saved with { Outputs = ["A", "disconnected"] }) &&
              !AudioRouting.CanResume(ports, saved with { Audio = saved.Audio with { Driver = "Missing" } }),
            "automatic startup requires the saved driver, input and playback channels");
        var route = new AudioRouting(windows, WasapiMode.Shared, Input: 1, Left: 1, Right: 2);
        static string Tip(AudioRouting r) => r.Warning(true, 48000, ProcessingMode.Auto, 2);
        Check(route.OutputRate == 48000 &&
              Tip(route) == "Windows input is 44100 Hz and output is 48000 Hz. Match them in Windows Sound for lower latency." &&
              Tip(route with { Left = 0 }).Contains("output is 96000 Hz") &&
              !Tip(route with { Mode = WasapiMode.Exclusive }).Contains("Windows Sound"),
            "WASAPI shared checks the first connected output against the input mix rate");

        var empty = route with { Input = 0, Left = 0, Right = 0 };
        Check(empty.CanApply(start: false, changed: false, playing: true) &&
              !empty.CanApply(start: true, changed: false, playing: false) &&
              (empty with { Profile = jack }).CanApply(start: true, changed: false, playing: false),
            "folder-only edits and manual PipeWire patching allow unconnected channels");

        var outputOnly = empty with { Right = 2 };
        Check(!outputOnly.CanApply(start: false, changed: true, playing: true) &&
              outputOnly.CanApply(start: false, changed: true, playing: false) &&
              !outputOnly.CanApply(start: true, changed: true, playing: false),
            "WASAPI needs an input to start or restart live monitoring");
        Check(Tip(route with { Profile = jack }) == "" && Tip(route with { Mode = WasapiMode.Exclusive }) == "" &&
              outputOnly.Warning(false, 48000, ProcessingMode.Auto, 2) == "Select an instrument input.",
            "valid audio routes have no extra tips and missing channels explain disabled controls");

        var stats = default(AudioStats) with { Frames = 240, WindowsStream = new(WindowsPath.SharedEngine, 480, 240) };
        var latency = new StreamLatency(.0025, .005);
        Check(Math.Abs(latency.Milliseconds(false) - 7.5) < .0001 && new StreamLatency(0, .005).Milliseconds(false) == 0 &&
              AudioStatus.Summary(48000, 4, 48000, null).StartsWith("Latency —") &&
              AudioStatus.Summary(48000, 4, 48000, stats).StartsWith("Latency —") &&
              AudioStatus.Summary(48000, 4, 48000, stats with { LatencyMs = 7.5 }).StartsWith("Latency 7.50 ms"),
            "latency uses both reported directions and never substitutes a buffer duration");
        Check(AudioStatus.Summary(44100, 2, 48000, stats).EndsWith("Shared now · 240 output / 480 input frames at 48000 Hz") &&
              AudioStatus.Footer(stats, new AudioConfig(AudioConfig.Windows, 128, 44100), 48000, false)
                  .Contains("240 frames (128 requested)"),
            "settings and footer distinguish active stream timing from requested timing");
    }
}
