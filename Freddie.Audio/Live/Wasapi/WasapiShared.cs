using System.Diagnostics;
using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Audio;

internal sealed class WasapiShared(AudioConfig config, AudioBlock process, string? source, int inputChannel,
    string sink, int left, int right, float[] input, float[] output) : IDisposable
{
    readonly AutoResetEvent wake = new(false);
    readonly ManualResetEventSlim ready = new();
    readonly CaptureQueue queue = new();
    Thread? thread;
    volatile bool stopping;
    volatile int frames, outputDrops;
    volatile bool failed;
    public int Frames => frames;
    public bool Failed => failed;
    public int Xruns => outputDrops + queue.Xruns;
    public WindowsStreamInfo Info { get; private set; }
    public StreamLatency Latency { get; private set; }

    public bool TryStart()
    {
        thread = new Thread(Run) { Name = "Freddie WASAPI", IsBackground = true };
        thread.Start();
        ready.Wait();
        return !failed;
    }

    void Run()
    {
        bool initialized = false;
        nint priority = 0;
        try
        {
            Marshal.ThrowExceptionForHR(CoInitializeEx(0, 0));
            initialized = true;
            nint handle = wake.SafeWaitHandle.DangerousGetHandle();
            using var playback = new WasapiClient(sink, config, Math.Max(left, right), handle);
            using var capture = source == null ? null : new WasapiClient(source, config, inputChannel, 0);
            Info = new(WindowsPath.SharedEngine, capture?.Period ?? 0, playback.Period);
            Latency = new(capture?.LatencySeconds ?? 0, playback.LatencySeconds);
            frames = playback.Period;
            try { priority = AvSetMmThreadCharacteristicsW("Pro Audio", out _); }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }

            // Keep one period queued even on drivers with a much larger
            // endpoint buffer. Zero padding just after a wake is normal here.
            int target = playback.Period;
            playback.Output(target).Clear();
            playback.ReleaseOutput(target);
            capture?.Start();
            playback.Start();
            long last = Stopwatch.GetTimestamp();
            long deadline = 2L * Stopwatch.Frequency * target / config.Rate;
            int primed = 0, late = 0, balance = 0;
            while (!stopping)
            {
                if (WaitForSingleObject(handle, 2000) != 0) throw new IOException(Locale.Get("wasapi.renderEvent"));
                if (stopping) break;
                int count = target - playback.Padding();
                long now = Stopwatch.GetTimestamp();
                if (count <= 0)
                {
                    if (now - last > Stopwatch.Frequency) throw new IOException(Locale.Get("wasapi.stopped"));
                    continue;
                }
                bool missed = now - last >= deadline;
                last = now;
                if (primed < 6)
                {
                    // Verify that short periods actually deliver regular wakes
                    // before sending any audio. A failed probe stays silent.
                    if (primed > 0 && missed && ++late >= 3)
                        throw new IOException(Locale.Get("wasapi.underrun"));
                    playback.Output(count).Clear();
                    playback.ReleaseOutput(count);
                    if (capture != null)
                    {
                        int captured = Drain(capture, discard: true);
                        // Ignore startup skew, then allow a whole packet at
                        // either edge of this short measurement interval.
                        if (primed != 0) balance += captured - count;
                    }
                    if (++primed == 6)
                    {
                        if (capture != null && Math.Abs(balance) > 2 * Math.Max(capture.Period, target))
                            throw new IOException(Locale.Get("wasapi.drift"));
                        ready.Set();
                    }
                    continue;
                }
                if (missed) outputDrops++;
                Render(playback, capture, count);
            }
        }
        catch (Exception) { failed = true; }
        finally
        {
            if (priority != 0) AvRevertMmThreadCharacteristics(priority);
            if (initialized) CoUninitialize();
            ready.Set();
        }
    }

    unsafe int Drain(WasapiClient capture, bool discard)
    {
        // Drain complete packets, releasing each before running the DSP.
        int total = 0;
        while (total < capture.Capacity)
        {
            int n = capture.Capture(out float* data, out int flags);
            if (n == 0) break;
            try
            {
                var samples = (flags & 2) != 0 ? default : new ReadOnlySpan<float>(data, n * capture.Channels);
                if (!discard) queue.Push(samples, n, capture.Channels, inputChannel, flags);
            }
            finally { capture.ReleaseCapture(n); }
            total += n;
        }
        return total;
    }

    void Render(WasapiClient playback, WasapiClient? capture, int count)
    {
        if (capture != null) Drain(capture, discard: false);
        var mono = input.AsSpan(0, count);
        if (capture == null) mono.Clear();
        else queue.Pop(mono, capture.Period);
        frames = count;
        process(mono, output.AsSpan(0, count));
        var dest = playback.Output(count);
        dest.Clear();
        for (int i = 0; i < count; i++) dest[i * playback.Channels + left] = dest[i * playback.Channels + right] = output[i];
        playback.ReleaseOutput(count);
    }

    public void Dispose()
    {
        stopping = true;
        wake.Set();
        thread?.Join();
        wake.Dispose();
        ready.Dispose();
    }

    [DllImport("ole32")] static extern int CoInitializeEx(nint reserved, int model);
    [DllImport("ole32")] static extern void CoUninitialize();
    [DllImport("kernel32")] static extern uint WaitForSingleObject(nint handle, uint timeout);
    [DllImport("avrt", ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern nint AvSetMmThreadCharacteristicsW(string name, out int index);
    [DllImport("avrt")] static extern bool AvRevertMmThreadCharacteristics(nint handle);
}
