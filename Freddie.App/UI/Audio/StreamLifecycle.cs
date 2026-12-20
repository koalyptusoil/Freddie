using Avalonia.Threading;
using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed partial class AmpWindow
{
    static readonly TimeSpan MeterInterval = TimeSpan.FromMilliseconds(40);
    readonly DispatcherTimer timer = new() { Interval = MeterInterval };
    readonly Func<AudioConfig, IAudioSession> openAudio;
    AudioConfig audio;
    internal AudioConfig AudioSettings => audio;
    IAudioSession? device;
    AudioStats stats;
    Controls lastSent;
    Controls Current => new(sound, tuning ? TuningNotes.From(Targets) : default, concertA, tuning && tunerMuted, slot, revision);
    string? source;
    string[] sinks = [];
    string status = Locale.Get("status.standby"), format = Locale.Get("status.offline");

    void PublishControls()
    {
        if (device == null || Current == lastSent) return;
        try { device.Change(Current); lastSent = Current; }
        catch (IOException e) { Stop(); status = e.Message; }
    }

    void RefreshAudio()
    {
        if (device == null) return;
        Span<Pitch> notes = stackalloc Pitch[TuningNotes.Capacity];
        try
        {
            var next = device.Poll(notes);
            if (next.Failed) throw new IOException(Locale.Get("status.disconnected"));
            if (tuning) ReadPitches(notes);
            if (next.Frames != stats.Frames || next.Xruns != stats.Xruns || next.Overruns != stats.Overruns
                || next.Protected != stats.Protected || next.Collections != stats.Collections)
            {
                format = AudioStatus.Footer(next, audio, device.Ports.Rate, showFallback: library != null);
            }
            stats = next;
        }
        catch (IOException e) { Stop(); status = e.Message; }
        DrawAudioUpdate();
    }

    void Stop()
    {
        if (!closed) ReleasePatch();
        timer.Stop();
        device?.Dispose();
        device = null; stats = default; ClearReadings();
        status = Locale.Get("status.standby"); format = Locale.Get("status.offline");
    }

    void Start(IAudioSession io)
    {
        bool rateChanged = irRate != io.Ports.Rate;
        if (rateChanged)
        {
            impulse = DesignerSources.Load(sound, irPath, io.Ports.Rate);
            compiled = CabinetKey;
            irRate = io.Ports.Rate;
        }
        PreparePatches(io, rateChanged);
        lastSent = Current;
        io.Start(new RouteOptions(false, source, sinks), lastSent, impulse);
        device = io;
        format = Locale.Get("status.opening");
        status = source ?? Locale.Get("status.manual");
        timer.Start();
    }
}
