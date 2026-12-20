using System.Runtime.InteropServices;
using System.Text.Json;
using Freddie.Localization;

namespace Freddie.App;

// Both ends run the same executable. Keep byte values, packet layouts and
// acknowledgement points stable. Audio samples never traverse the pipe.
static class WorkerProtocol
{
    public const string Argument = "--audio-worker";
    public const string Configuration = "FREDDIE_AUDIO";
    const int MaxSetupBytes = 1 << 20;
    public enum Op : byte { Start = 0, Change = 1, Cabinet = 2, PreparePatch = 3, Poll = 4, Quit = 5 }

    public static void Write<T>(Stream pipe, T value) where T : unmanaged =>
        pipe.Write(MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref value, 1)));

    public static T Read<T>(Stream pipe) where T : unmanaged
    {
        T value = default;
        pipe.ReadExactly(MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref value, 1)));
        return value;
    }

    // JSON is only used during setup or on a fatal error.
    public static void WriteJson<T>(Stream pipe, T value)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(value);
        Write(pipe, data.Length);
        pipe.Write(data);
    }

    public static T ReadJson<T>(Stream pipe)
    {
        int length = Read<int>(pipe);
        if (length is < 1 or > MaxSetupBytes) throw new InvalidDataException(Locale.Get("engine.invalidPacket"));
        byte[] data = new byte[length];
        pipe.ReadExactly(data);
        return JsonSerializer.Deserialize<T>(data) ?? throw new InvalidDataException(Locale.Get("engine.missingPacket"));
    }

    public static void CheckStatus(Stream receive)
    {
        int code = receive.ReadByte();
        if (code < 0) throw new IOException(Locale.Get("engine.workerClosed"));
        if (code != 0) throw new IOException(ReadJson<string>(receive));
    }

    public static void SendIR(Stream send, ReadOnlySpan<float> samples)
    {
        Write(send, samples.Length);
        send.Write(MemoryMarshal.AsBytes(samples));
        send.Flush();
    }

    public static ReadOnlySpan<float> ReadIR(Stream pipe, float[] buffer, bool allowEmpty = false)
    {
        int n = Read<int>(pipe);
        if (n < (allowEmpty ? 0 : 1) || n > buffer.Length) throw new InvalidDataException(Locale.Get("engine.invalidCabinet"));
        pipe.ReadExactly(MemoryMarshal.AsBytes(buffer.AsSpan(0, n)));
        return buffer.AsSpan(0, n);
    }
}
