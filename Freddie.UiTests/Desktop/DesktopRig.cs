using Freddie.App;

// The playback, effects and tuner scenarios intentionally share one stream.
// Counting opens catches unintended restarts when switching views or patches.
sealed class DesktopRig
{
    public MockAudio Audio { get; } = new();
    public AmpWindow Window { get; }
    public int Opens { get; private set; }

    public DesktopRig()
    {
        Window = new AmpWindow(config =>
        {
            Opens++;
            Audio.BufferSize = config.Frames == 0 ? 512 : config.Frames;
            return Audio;
        });
    }
}
