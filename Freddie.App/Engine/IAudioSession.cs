using Freddie.Audio;
using Freddie.Dsp;

namespace Freddie.App;

// Blittable snapshots shared by two instances of the same executable.
readonly record struct Controls(Settings Sound, TuningNotes Tuning, int Reference, bool Mute, int Slot = 0, int Revision = 0);
readonly record struct AudioStats(float InputPeak, float OutputPeak, float Reduction, float ReductionPeak, bool LimiterLight,
    int Frames, bool Failed, int Xruns, long Calls, long Overruns, long WorstTicks, long TotalTicks,
    long Allocations, long WorkerBytes, int Collections, bool Protected, WindowsStreamInfo WindowsStream, PatchStats Patches,
    double LatencyMs);
record Ports(int Rate, int Frames, AudioProfile[] Profiles);
record RouteOptions(bool Demo, string? Source, string[] Sinks);

interface IAudioSession : IDisposable
{
    Ports Ports { get; }
    void Start(RouteOptions route, Controls controls, ReadOnlySpan<float> ir);
    void Change(Controls controls);
    void Cabinet(ReadOnlySpan<float> ir);
    void PreparePatch(int slot, Settings sound, ReadOnlySpan<float> ir);
    AudioStats Poll(Span<Pitch> notes);
}
