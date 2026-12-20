using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Audio;

sealed class AlsaMidi : IMidiInput
{
    const string Lib = "libasound.so.2";
    const int Read = 1, Write = 2, SubscribeRead = 32, SubscribeWrite = 64;
    const int Midi = 2, Hardware = 1 << 16, Application = 1 << 20;
    nint seq;
    readonly MidiInbox inbox;

    static int Check(int result)
    {
        if (result < 0) throw new IOException(Locale.Format("midi.alsa", Marshal.PtrToStringUTF8(snd_strerror(result))));
        return result;
    }

    static nint Open()
    {
        Check(snd_seq_open(out var handle, "default", 2, 1)); // input, nonblocking
        return handle;
    }

    public static MidiSource[] Scan()
    {
        var hardware = new List<MidiSource>();
        var software = new List<MidiSource>();
        nint handle = Open(), c = 0, p = 0;
        try
        {
            Check(snd_seq_client_info_malloc(out c));
            Check(snd_seq_port_info_malloc(out p));
            snd_seq_client_info_set_client(c, -1);
            while (snd_seq_query_next_client(handle, c) == 0)
            {
                int client = snd_seq_client_info_get_client(c);
                if (client == 0) continue; // System timer and announce ports
                snd_seq_port_info_set_client(p, client);
                snd_seq_port_info_set_port(p, -1);
                while (snd_seq_query_next_port(handle, p) == 0)
                {
                    int caps = snd_seq_port_info_get_capability(p);
                    if ((caps & (Read | SubscribeRead)) != (Read | SubscribeRead)) continue;
                    int port = snd_seq_port_info_get_port(p);
                    var name = Marshal.PtrToStringUTF8(snd_seq_port_info_get_name(p));
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    var list = (snd_seq_port_info_get_type(p) & Hardware) != 0 ? hardware : software;
                    list.Add(new(name, box => new AlsaMidi(box, client, port)));
                }
            }
        }
        finally
        {
            if (c != 0) snd_seq_client_info_free(c);
            if (p != 0) snd_seq_port_info_free(p);
            snd_seq_close(handle);
        }
        return [.. hardware, new("Freddie MIDI In (manual routing)", box => new AlsaMidi(box, -1, -1))
            { Label = Locale.Get("midi.manualInput") }, .. software];
    }

    AlsaMidi(MidiInbox inbox, int client, int source)
    {
        this.inbox = inbox;
        seq = Open();
        try
        {
            Check(snd_seq_set_client_name(seq, "Freddie"));
            int port = Check(snd_seq_create_simple_port(seq, "Freddie MIDI In", Write | SubscribeWrite, Midi | Application));
            if (client >= 0) Check(snd_seq_connect_from(seq, port, client, source));
        }
        catch { Dispose(); throw; }
    }

    public void Poll()
    {
        for (int i = 0; i < 512; i++)
        {
            int result = snd_seq_event_input(seq, out var ev);
            if (result == -11) break; // EAGAIN
            if (result == -28) continue; // queue overrun
            Check(result);
            // snd_seq_event_t, data.control at offset 16.
            if (ev != 0 && Marshal.ReadByte(ev) == 10)
                inbox.Receive(0xb0 + Marshal.ReadByte(ev, 16), Marshal.ReadInt32(ev, 20), Marshal.ReadInt32(ev, 24));
        }
    }

    public void Dispose()
    {
        if (seq != 0) snd_seq_close(seq);
        seq = 0;
    }

    [DllImport(Lib)] static extern nint snd_strerror(int error);
    [DllImport(Lib)] static extern int snd_seq_open(out nint seq, string name, int streams, int flags);
    [DllImport(Lib)] static extern int snd_seq_close(nint seq);
    [DllImport(Lib)] static extern int snd_seq_set_client_name(nint seq, string name);
    [DllImport(Lib)] static extern int snd_seq_create_simple_port(nint seq, string name, int caps, int type);
    [DllImport(Lib)] static extern int snd_seq_connect_from(nint seq, int port, int client, int source);
    [DllImport(Lib)] static extern int snd_seq_event_input(nint seq, out nint ev);
    [DllImport(Lib)] static extern int snd_seq_client_info_malloc(out nint info);
    [DllImport(Lib)] static extern void snd_seq_client_info_free(nint info);
    [DllImport(Lib)] static extern int snd_seq_port_info_malloc(out nint info);
    [DllImport(Lib)] static extern void snd_seq_port_info_free(nint info);
    [DllImport(Lib)] static extern void snd_seq_client_info_set_client(nint info, int client);
    [DllImport(Lib)] static extern int snd_seq_client_info_get_client(nint info);
    [DllImport(Lib)] static extern void snd_seq_port_info_set_client(nint info, int client);
    [DllImport(Lib)] static extern void snd_seq_port_info_set_port(nint info, int port);
    [DllImport(Lib)] static extern int snd_seq_port_info_get_port(nint info);
    [DllImport(Lib)] static extern int snd_seq_port_info_get_capability(nint info);
    [DllImport(Lib)] static extern int snd_seq_port_info_get_type(nint info);
    [DllImport(Lib)] static extern nint snd_seq_port_info_get_name(nint info);
    [DllImport(Lib)] static extern int snd_seq_query_next_client(nint seq, nint info);
    [DllImport(Lib)] static extern int snd_seq_query_next_port(nint seq, nint info);
}
