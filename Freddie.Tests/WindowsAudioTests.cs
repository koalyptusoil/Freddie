using Freddie.Audio;
using System.Text.Json;

static class WindowsAudioTests
{
    public static void Run()
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
            Console.WriteLine("PASS  " + message);
        }
        var legacy = JsonSerializer.Deserialize<AudioConfig>("""{"Driver":"Windows Audio (WASAPI)","Rate":48000,"Frames":128}""")!;
        Check(legacy.Mode == WasapiMode.Shared && legacy.Frames == 128, "legacy Windows settings use Shared and preserve buffer size");
        Check(legacy.Processing == ProcessingMode.Auto, "legacy audio settings default to automatic patch processing");
        var exclusive = legacy with { Mode = WasapiMode.Exclusive, Processing = ProcessingMode.MultiCore };
        Check(JsonSerializer.Deserialize<AudioConfig>(JsonSerializer.Serialize(exclusive)) == exclusive, "exclusive access persists in JSON");
        var info = PortAudioDevice.WasapiInfo.Create(true);
        Check(info.Size == 56 && info.Host == 13 && info.Version == 1 && info.Flags == 17 && info.Priority == 6 &&
            PortAudioDevice.WasapiInfo.Create(false).Flags == 16, "WASAPI host ABI and exclusive flags match the bundled 64-bit PortAudio");
        int[] Periods(int request) => WasapiClient.Periods(request, 48, 96, 480, 480, 240);
        Check(Periods(0).SequenceEqual(new[] { 96, 144, 192, 240, 480 }), "automatic mode tries minimum, alternatives, active period and default");
        Check(Periods(128)[0] == 144 && Periods(32)[0] == 96, "manual WASAPI period respects fundamental step and device minimum");
        Check(Periods(1024).Length == 0 && WasapiClient.Periods(0, 0, 0, 0, 0, 0).Length == 0,
            "large callback requests and unsupported engines use compatibility mode");
        var queue = new CaptureQueue();
        Span<float> samples = stackalloc float[4];
        queue.Push([0, 1, 0, 2, 0, 3], 3, 2, 1, 1);
        queue.Push([0, 4, 0, 5, 0, 6], 3, 2, 1, 0);
        queue.Pop(samples, 3);
        Check(samples.SequenceEqual([1f, 2f, 3f, 4f]) && queue.Xruns == 0, "capture combines differing packet sizes and picks one input channel");
        queue.Push([], 2, 2, 1, 2);
        queue.Pop(samples, 3);
        Check(samples.SequenceEqual([5f, 6f, 0f, 0f]), "silent WASAPI packets preserve preceding samples");
        queue.Pop(samples, 3);
        Check(samples.SequenceEqual([0f, 0f, 0f, 0f]) && queue.Xruns == 1, "empty capture reports a dropout and never repeats stale input");
        Span<float> source = stackalloc float[128];
        source.Fill(.375f);
        var before = GC.GetAllocatedBytesForCurrentThread();
        bool continuous = true;
        for (int i = 0; i < 5000; i++)
        {
            queue.Push(source, 128, 1, 0, 0);
            queue.Pop(source, 128);
            continuous &= source[0] == .375f && source[^1] == .375f;
        }
        Check(continuous && GC.GetAllocatedBytesForCurrentThread() == before, "capture wraps without managed allocation");
    }
}
