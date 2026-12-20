namespace Freddie.Audio;

// A clocked duplex stream uses a single callback to avoid drift between endpoints.
// The backend handles native formats and channel routing. Spans expire on return.
public delegate void AudioBlock(ReadOnlySpan<float> input, Span<float> output);

// Both directions must be known for live monitoring. A playback-only
// demo has no capture path. Zero means the driver has no usable report.
public readonly record struct StreamLatency(double InputSeconds, double OutputSeconds)
{
    public double Milliseconds(bool outputOnly)
    {
        if (!(OutputSeconds > 0) || (!outputOnly && !(InputSeconds > 0))) return 0;
        double ms = 1000 * (OutputSeconds + (outputOnly ? 0 : InputSeconds));
        return double.IsFinite(ms) ? ms : 0;
    }
}

public interface ILiveAudio : IDisposable
{
    int Rate { get; }
    int BufferSize { get; }
    string[] Inputs { get; }
    string[] Outputs { get; }
    bool Failed { get; }
    int Xruns => 0;
    StreamLatency Latency => default;
    WindowsStreamInfo WindowsStream => default;
    AudioProfile[] Profiles => [new(AudioConfig.PipeWire, Inputs, Outputs, AudioConfig.CommonSizes)];
    void Start(AudioBlock process, string? source, params string[] destinations);
    void Stop();
}
