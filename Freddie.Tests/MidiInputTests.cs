using System.Runtime.InteropServices;
using Freddie.Audio;

static class MidiInputTests
{
    public static void Run(Action<bool, string> check)
    {
        var box = new MidiInbox();
        box.Packet([0x90, 60, 70, 0x80, 60, 0, 0xf8, 0xe0, 11, 54, 0xc0, 35, 0xf0, 0x1b, 72, 4, 0xf7]);
        check(!box.Changed(), "MIDI Learn ignores notes, pitch, program change, clock and SysEx");
        box.Packet([0xbf, 127, 0, 33, 0xf8, 17, 0xb0, 0, 127]);
        check(box.TakeFirst() == 2047 && box.Take(16,127) == 0 && box.Take(16,33) == 17 &&
            box.Take(1,0) == 127 && box.Take(1,0) < 0, "MIDI running status, interleaved clock and endpoint values");
        box.Receive(0xb4, 200, 40);
        box.Receive(0xb4, 1, -1);
        check(box.TakeFirst() == -1, "out-of-range MIDI bytes rejected");
        box.Clear();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50000; i++) box.Receive(0xb4, 11, i % 128);
        long used = GC.GetAllocatedBytesForCurrentThread() - before;
        check(used == 0 && box.Changed() && box.Take(5, 11) == 49999 % 128, "50,000 MIDI updates coalesce without allocating");
    }

    // An ephemeral sequencer source only sends to its own subscribers.
    public static void AlsaLoopback()
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        if (snd_seq_open(out nint seq, "default", 1, 0) < 0) throw new IOException("Cannot open ALSA sequencer.");
        try
        {
            var name = $"Freddie test {Environment.ProcessId}";
            int port = snd_seq_create_simple_port(seq, name, 1 | 32, 2 | (1 << 20));
            if (port < 0) throw new IOException("Cannot create test port.");
            var box = new MidiInbox();
            using var input = MidiSource.Scan().Single(s => s.Name == name).Open(box);
            var message = new byte[28];
            message[0] = 10;
            message[3] = 253;
            message[13] = (byte)port;
            message[14] = 254;
            message[15] = 253;
            message[16] = 2;
            message[20] = 11;
            message[24] = 115;
            if (snd_seq_event_output_direct(seq, message) < 0) throw new IOException("Sequencer send failed.");
            if (!SpinWait.SpinUntil(() => { input.Poll(); return box.Changed(); }, 2000) ||
                box.TakeFirst() != 267 || box.Take(3, 11) != 115)
                throw new Exception("Missing or invalid controller event.");
            Console.WriteLine("PASS  ALSA sequencer discovery, subscription and channel 3 CC 11 loopback");
        }
        finally { snd_seq_close(seq); }
    }

    [DllImport("libasound.so.2")] static extern int snd_seq_open(out nint seq, string name, int streams, int flags);
    [DllImport("libasound.so.2")] static extern int snd_seq_close(nint seq);
    [DllImport("libasound.so.2")] static extern int snd_seq_create_simple_port(nint seq, string name, int caps, int type);
    [DllImport("libasound.so.2")] static extern int snd_seq_event_output_direct(nint seq, byte[] ev);
}
