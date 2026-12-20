using Freddie.Audio;

sealed class MockAudio : ILiveAudio
{
    public bool Windows { get; init; }
    public bool Busy { get; init; }
    public AudioProfile[] Profiles => Windows ?
        [new(AudioConfig.Windows, ["Bass interface   ·   Ch 1"], ["Bass interface   ·   Ch 1", "Bass interface   ·   Ch 2"], AudioConfig.CommonSizes, 0, [48000], [48000, 48000]),
         new("ASIO · Bass interface", Inputs, Outputs, [128], 128)] :
        [new(AudioConfig.PipeWire, Inputs, Outputs, AudioConfig.CommonSizes)];
    public int Rate => 48000;
    public int BufferSize { get; set; } = 128;
    public StreamLatency Latency { get; set; }
    public string[] Inputs => ["bass"];
    public string[] Outputs => ["dac:playback_FL", "dac:playback_FR"];
    public bool Failed => false;
    public string? Input;
    public string[] Sinks = [];
    AudioBlock? process;
    public bool Running => process != null;
    public void Start(AudioBlock callback, string? input, params string[] sinks)
    {
        if (Busy) throw new IOException("Device busy");
        process = callback; Input = input; Sinks = sinks;
    }
    public void Process(Span<float> block) => process!(block, block);
    static readonly float[] Riff = Demo.Generate(48000);
    public float[] Pull()
    {
        var samples = Riff[..4096];
        process!(samples, samples);
        return samples;
    }
    public void FeedQuietChord()
    {
        var samples = new float[48000];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (float)(.0004 * (Math.Sin(2 * Math.PI * 41.20344 * i / Rate) + Math.Sin(2 * Math.PI * 73.41619 * i / Rate)));
        process!(samples, samples);
    }
    public void Stop() => process = null;
    public void Dispose() => Stop();
}
