namespace Freddie.Audio;

public interface IAudioInput : IDisposable
{
    int Rate { get; }
    int Read(Span<float> samples);
}

public interface IAudioOutput : IDisposable
{
    int Rate { get; }
    void Write(ReadOnlySpan<float> samples);
}
