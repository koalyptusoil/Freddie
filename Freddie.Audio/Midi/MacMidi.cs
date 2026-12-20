using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Audio;

sealed class MacMidi : IMidiInput
{
    const string Lib = "/System/Library/Frameworks/CoreMIDI.framework/CoreMIDI";
    const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    const uint Utf8 = 0x08000100;
    readonly ReadProc callback;
    uint client, port;

    public static MidiSource[] Scan()
    {
        var ports = new List<MidiSource>();
        var framework = NativeLibrary.Load(Lib);
        try
        {
            nint key = Marshal.ReadIntPtr(NativeLibrary.GetExport(framework, "kMIDIPropertyDisplayName"));
            var count = MIDIGetNumberOfSources();
            for (nuint i = 0; i < count; i++)
            {
                uint source = MIDIGetSource(i);
                if (source == 0 || MIDIObjectGetStringProperty(source, key, out var name) != 0 || name == 0) continue;
                try
                {
                    var buffer = new byte[1024];
                    if (CFStringGetCString(name, buffer, buffer.Length, Utf8))
                        ports.Add(new(System.Text.Encoding.UTF8.GetString(buffer, 0, Array.IndexOf(buffer, (byte)0)),
                            box => new MacMidi(box, source)));
                }
                finally { CFRelease(name); }
            }
        }
        finally { NativeLibrary.Free(framework); }
        return ports.ToArray();
    }

    MacMidi(MidiInbox inbox, uint source)
    {
        callback = (list, _, _) => Read(list, inbox);
        nint name = CFStringCreateWithCString(0, "Freddie MIDI In", Utf8);
        try
        {
            if (MIDIClientCreate(name, 0, 0, out client) != 0 ||
                MIDIInputPortCreate(client, name, callback, 0, out port) != 0 ||
                MIDIPortConnectSource(port, source, 0) != 0)
                throw new IOException(Locale.Get("midi.coreMidi"));
        }
        catch { Dispose(); throw; }
        finally { CFRelease(name); }
    }

    static unsafe void Read(nint list, MidiInbox inbox)
    {
        // MIDI 1.0 MIDIPacketList has 4-byte packing. MIDIPacketNext
        // rounds the variable-size payload to a word boundary on ARM.
        var packet = (byte*)list + 4;
        int count = Marshal.ReadInt32(list);
        for (int i = 0; i < count; i++)
        {
            int length = packet[8] | packet[9] << 8;
            inbox.Packet(new ReadOnlySpan<byte>(packet + 10, length));
            packet += 10 + length;
            if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
                packet = (byte*)(((nuint)packet + 3) & ~(nuint)3);
        }
    }

    public void Dispose()
    {
        if (port != 0) MIDIPortDispose(port);
        if (client != 0) MIDIClientDispose(client);
        port = client = 0;
        GC.KeepAlive(callback);
    }

    delegate void ReadProc(nint list, nint context, nint source);
    [DllImport(Lib)] static extern nuint MIDIGetNumberOfSources();
    [DllImport(Lib)] static extern uint MIDIGetSource(nuint index);
    [DllImport(Lib)] static extern int MIDIObjectGetStringProperty(uint obj, nint key, out nint value);
    [DllImport(Lib)] static extern int MIDIClientCreate(nint name, nint notify, nint context, out uint client);
    [DllImport(Lib)] static extern int MIDIInputPortCreate(uint client, nint name, ReadProc callback, nint context, out uint port);
    [DllImport(Lib)] static extern int MIDIPortConnectSource(uint port, uint source, nint context);
    [DllImport(Lib)] static extern int MIDIPortDispose(uint port);
    [DllImport(Lib)] static extern int MIDIClientDispose(uint client);
    [DllImport(CF)] static extern nint CFStringCreateWithCString(nint allocator, string text, uint encoding);
    [DllImport(CF)] [return: MarshalAs(UnmanagedType.I1)]
    static extern bool CFStringGetCString(nint text, [Out] byte[] buffer, nint size, uint encoding);
    [DllImport(CF)] static extern void CFRelease(nint obj);
}
