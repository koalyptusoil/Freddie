namespace Freddie.Audio;

// Render events are the only clock. Capture can arrive in differently sized
// packets. Hold just the unused samples and bound backlog after a late wake.
internal sealed class CaptureQueue
{
    readonly float[] samples = new float[131072];
    const int Mask = 131071;
    int read, count;
    bool started;
    public int Xruns { get; private set; }

    public void Push(ReadOnlySpan<float> input, int frames, int channels, int channel, int flags)
    {
        if (started && (flags & 1) != 0) Xruns++; // AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY
        if (count + frames > samples.Length)
        {
            int skip = count + frames - samples.Length;
            read = (read + skip) & Mask;
            count -= skip;
            Xruns++;
        }
        int write = read + count;
        for (int i = 0; i < frames; i++)
            samples[(write + i) & Mask] = input.IsEmpty ? 0 : input[i * channels + channel];
        count += frames;
    }

    public void Pop(Span<float> block, int capturePeriod)
    {
        if (count > block.Length + 2 * capturePeriod)
        {
            read = (read + count - block.Length) & Mask;
            count = block.Length;
            Xruns++;
        }
        if (count < block.Length)
        {
            if (started) Xruns++;
            // Keep partial packets in order while initially filling the queue.
            block[..(block.Length - count)].Clear();
            block = block[(block.Length - count)..];
        }
        if (!block.IsEmpty) started = true;
        for (int i = 0; i < block.Length; i++) block[i] = samples[(read + i) & Mask];
        count -= block.Length;
        read = (read + block.Length) & Mask;
    }
}
