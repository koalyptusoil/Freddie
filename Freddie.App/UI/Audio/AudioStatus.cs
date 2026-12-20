using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// The requested buffer and sample rate can differ from the running stream.
static class AudioStatus
{
    public static string Summary(int hz, int factor, int streamRate, AudioStats? activeStats)
    {
        string summary = activeStats is { LatencyMs: > 0 } live
            ? Locale.Format("status.latency", live.LatencyMs) : Locale.Get("status.noLatency");
        summary += Locale.Format("status.dsp", factor, factor * hz / 1000.0);
        if (activeStats is { Frames: > 0 } stats)
        {
            var patches = stats.Patches;
            summary += patches.Failed ? Locale.Get("status.workersFailed") :
                patches.Assigned == 1 ? Locale.Get("status.oneHelper") :
                patches.Assigned > 1 ? Locale.Format("status.multiThread", patches.Assigned) :
                Locale.Get("status.singleThread");
            if (stats.Calls > 0)
            {
                double ms = 1000.0 * stats.TotalTicks / System.Diagnostics.Stopwatch.Frequency / stats.Calls;
                summary += Locale.Format("status.callback", ms);
            }
            if (patches.Late > 0)
                summary += Locale.Format("status.late", patches.Late, patches.Deferred, patches.Missed);
            var active = stats.WindowsStream;
            summary += active.Path switch
            {
                WindowsPath.SharedEngine when active.CapturePeriod > 0 =>
                    Locale.Format("status.sharedDuplex", active.RenderPeriod, active.CapturePeriod, streamRate),
                WindowsPath.SharedEngine => Locale.Format("status.sharedOutput", active.RenderPeriod, streamRate),
                WindowsPath.SharedFallback => Locale.Format("status.compatibility", stats.Frames, streamRate),
                WindowsPath.SharedConversion => Locale.Format("status.conversion", stats.Frames, streamRate),
                _ => Locale.Format("status.current", stats.Frames, streamRate)
            };
        }
        return summary;
    }

    public static string Footer(AudioStats next, AudioConfig audio, int rate, bool showFallback)
    {
        string warning = next.Protected || !showFallback ? "" : Locale.Get("status.fallback");
        if (next.Xruns > 0 || next.Overruns > 0)
            warning += Locale.Format("status.xruns", next.Xruns, next.Overruns);
        string name = audio.Driver.Split(' ')[0].ToUpperInvariant();
        if (audio.Driver == AudioConfig.Windows) name = next.WindowsStream.Path switch
        {
            WindowsPath.Exclusive => Locale.Get("status.exclusive"),
            WindowsPath.SharedFallback or WindowsPath.SharedConversion => Locale.Get("status.sharedCompat"),
            _ => Locale.Get("status.shared")
        };
        string actual = next.Frames == 0 ? Locale.Get("status.starting") : Locale.Format("status.frames", next.Frames);
        if (next.Frames > 0 && audio.Frames > 0 && audio.Frames != next.Frames)
            actual += Locale.Format("status.requested", audio.Frames);
        int factor = Oversampling.Resolve(rate, audio.Oversampling);
        return Locale.Format("status.footer", warning, name, rate / 1000.0, actual, factor);
    }
}
