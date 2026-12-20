using System.Text;
using Freddie.Localization;

namespace Freddie.Audio;

public sealed class WaveInput : IAudioInput
{
    readonly BinaryReader reader;
    readonly int channels, bytes, format;
    long remaining;
    public int Rate { get; }
    public int Frames { get; }
    public WaveInput(string path)
    {
        reader = new(File.OpenRead(path));
        try
        {
            string Tag() => Encoding.ASCII.GetString(reader.ReadBytes(4));
            if (Tag() != "RIFF") throw new InvalidDataException(Locale.Get("wave.riff"));
            reader.ReadUInt32();
            if (Tag() != "WAVE") throw new InvalidDataException(Locale.Get("wave.data"));
            long data = 0;
            int align = 0;
            var stream = reader.BaseStream;
            while (stream.Position + 8 <= stream.Length)
            {
                string tag = Tag();
                uint length = reader.ReadUInt32();
                long end = stream.Position + length;
                if (end > stream.Length) throw new InvalidDataException(Locale.Get("wave.truncated"));
                if (tag == "fmt " && length >= 16)
                {
                    format = reader.ReadUInt16();
                    channels = reader.ReadUInt16();
                    Rate = reader.ReadInt32();
                    reader.ReadUInt32();
                    align = reader.ReadUInt16();
                    int bits = reader.ReadUInt16();
                    if (format == 65534 && length >= 40)
                    {
                        stream.Position += 8;
                        format = reader.ReadUInt16();
                    }
                    if (!(format == 1 && bits is 8 or 16 or 24 or 32 || format == 3 && bits is 32 or 64))
                        throw new InvalidDataException(Locale.Get("wave.encoding"));
                    bytes = bits / 8;
                }
                if (tag == "data") { data = stream.Position; remaining = length; }
                if (data != 0 && format != 0) break;
                stream.Position = end + (length & 1);
            }
            if (channels is < 1 or > 64 || Rate is < 8000 or > 192000 || align != bytes * channels ||
                data == 0 || remaining == 0 || remaining % align != 0)
                throw new InvalidDataException(Locale.Get("wave.invalid"));
            Frames = checked((int)(remaining / align));
            remaining = Frames;
            stream.Position = data;
        }
        catch { reader.Dispose(); throw; }
    }

    public int Read(Span<float> samples)
    {
        int n = (int)Math.Min(samples.Length, remaining);
        for (int i = 0; i < n; i++)
        {
            double sum = 0;
            for (int j = 0; j < channels; j++)
                sum += (format, bytes) switch
                {
                    (3, 4) => reader.ReadSingle(),
                    (3, 8) => reader.ReadDouble(),
                    (1, 1) => (reader.ReadByte() - 128) / 128.0,
                    (1, 2) => reader.ReadInt16() / 32768.0,
                    (1, 3) => (reader.ReadByte() + (reader.ReadInt16() << 8)) / 8388608.0,
                    _ => reader.ReadInt32() / 2147483648.0
                };
            samples[i] = (float)(sum / channels);
        }
        remaining -= n;
        return n;
    }
    public void Dispose() => reader.Dispose();
}

public sealed class WaveOutput : IAudioOutput
{
    readonly BinaryWriter writer;
    public int Rate { get; }
    public WaveOutput(string path, int rate)
    {
        Rate = rate;
        writer = new(File.Open(path, FileMode.CreateNew, FileAccess.Write));
        writer.Write("RIFF"u8); writer.Write(0); writer.Write("WAVEfmt "u8);
        writer.Write(16); writer.Write((short)3); writer.Write((short)1);
        writer.Write(rate); writer.Write(rate * 4); writer.Write((short)4); writer.Write((short)32);
        writer.Write("data"u8); writer.Write(0);
    }
    public void Write(ReadOnlySpan<float> samples)
    {
        foreach (float x in samples) writer.Write(x);
    }
    public void Dispose()
    {
        using var w = writer;
        uint length = checked((uint)w.BaseStream.Length);
        w.Seek(4, SeekOrigin.Begin); w.Write(length - 8);
        w.Seek(40, SeekOrigin.Begin); w.Write(length - 44);
    }
}
