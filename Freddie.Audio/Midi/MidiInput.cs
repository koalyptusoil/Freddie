namespace Freddie.Audio;

// MIDI stays in the controller process. Native callbacks only publish a
// controller value. The UI takes the most recent movement per channel/CC.
public sealed class MidiInbox
{
    readonly int[] values = new int[16 * 128];
    int first, dirty;

    public void Receive(int status, int cc, int value)
    {
        if (status is < 0xB0 or > 0xBF || cc is < 0 or > 127 || value is < 0 or > 127) return;
        int index = (status & 15) * 128 + cc;
        Interlocked.CompareExchange(ref first, index + 1, 0);
        Interlocked.Exchange(ref values[index], value + 1);
        Volatile.Write(ref dirty, 1);
    }

    public int TakeFirst() => Interlocked.Exchange(ref first, 0) - 1;
    public bool Changed() => Interlocked.Exchange(ref dirty, 0) != 0;
    public int Take(int channel, int cc) => Interlocked.Exchange(ref values[(channel - 1) * 128 + cc], 0) - 1;
    public void Clear()
    {
        Interlocked.Exchange(ref dirty, 0);
        Array.Clear(values);
        Interlocked.Exchange(ref first, 0);
    }

    // CoreMIDI supplies complete MIDI 1 packets. Accept running status
    // within a packet and skip interleaved real-time bytes.
    internal void Packet(ReadOnlySpan<byte> bytes)
    {
        int status = 0, number = -1;
        foreach (byte b in bytes)
        {
            if (b >= 0xf8) continue;
            if (b >= 0x80) { status = b; number = -1; }
            else if ((status & 0xf0) == 0xb0)
            {
                if (number == -1) number = b;
                else { Receive(status, number, b); number = -1; }
            }
        }
    }
}

public interface IMidiInput : IDisposable
{
    void Poll() { } // Sequencer backends can drain a nonblocking port here.
}

public sealed record MidiSource(string Name, Func<MidiInbox, IMidiInput> Open)
{
    // Keep the saved port name stable when the application language changes.
    public string? Label { get; init; }

    public static MidiSource[] Scan()
    {
        var ports = OperatingSystem.IsLinux() ? AlsaMidi.Scan() :
            OperatingSystem.IsWindows() ? WindowsMidi.Scan() :
            OperatingSystem.IsMacOS() ? MacMidi.Scan() : [];
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < ports.Length; i++)
        {
            string name = ports[i].Name;
            for (int n = 2; !names.Add(name); n++) name = $"{ports[i].Name} ({n})";
            ports[i] = ports[i] with { Name = name };
        }
        return ports;
    }
}
