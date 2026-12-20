using System.Runtime.InteropServices;
using Freddie.Localization;

namespace Freddie.Audio;

sealed class WindowsMidi : IMidiInput
{
    const string Lib = "winmm.dll";
    nint handle;
    readonly InputProc callback;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Caps
    {
        public ushort Manufacturer, Product;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public uint Support;
    }

    public static MidiSource[] Scan()
    {
        var ports = new List<MidiSource>();
        uint count = midiInGetNumDevs();
        for (uint i = 0; i < count; i++)
        {
            uint id = i;
            if (midiInGetDevCapsW(id, out var caps, (uint)Marshal.SizeOf<Caps>()) == 0)
                ports.Add(new(caps.Name, box => new WindowsMidi(box, id)));
        }
        return ports.ToArray();
    }

    WindowsMidi(MidiInbox inbox, uint id)
    {
        callback = (_, msg, _, data, _) =>
        {
            if (msg is 0x3c3 or 0x3cc) // MIM_DATA or MIM_MOREDATA
                inbox.Receive((byte)data, (byte)(data >> 8), (byte)(data >> 16));
        };
        if (midiInOpen(out handle, id, callback, 0, 0x30000) != 0)
            throw new IOException(Locale.Get("midi.windowsInput"));
        if (midiInStart(handle) == 0) return;
        Dispose();
        throw new IOException(Locale.Get("midi.windowsStart"));
    }

    public void Dispose()
    {
        if (handle == 0) return;
        midiInStop(handle);
        midiInReset(handle);
        midiInClose(handle);
        handle = 0;
        GC.KeepAlive(callback);
    }

    delegate void InputProc(nint input, uint message, nuint context, nuint data, nuint timestamp);
    [DllImport(Lib)] static extern uint midiInGetNumDevs();
    [DllImport(Lib)] static extern uint midiInGetDevCapsW(nuint id, out Caps caps, uint size);
    [DllImport(Lib)] static extern uint midiInOpen(out nint handle, uint id, InputProc callback, nuint context, uint flags);
    [DllImport(Lib)] static extern uint midiInStart(nint input);
    [DllImport(Lib)] static extern uint midiInStop(nint input);
    [DllImport(Lib)] static extern uint midiInReset(nint input);
    [DllImport(Lib)] static extern uint midiInClose(nint input);
}
