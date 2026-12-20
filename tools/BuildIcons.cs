// Run from the project root with dotnet run --file tools/BuildIcons.cs.
// Package the same artwork at the native icon sizes. No UI or DSP startup.
#:property PublishAot=false
#:package SkiaSharp@2.88.9
#:package SkiaSharp.NativeAssets.Linux@2.88.9
using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

const string output = "Freddie.App/Icons";
Directory.CreateDirectory(output);
var source = File.ReadAllBytes("logo.png");
using var logo = SKBitmap.Decode(source);
if (logo == null || logo.Width != logo.Height)
    throw new InvalidDataException("Expected a square logo.png.");

byte[] Png(int side)
{
    if (logo.Width == side) return source;
    using var bitmap = logo.Resize(new SKImageInfo(side, side), SKFilterQuality.Medium);
    using var bytes = bitmap.Encode(SKEncodedImageFormat.Png, 100);
    return bytes.ToArray();
}

var images = new[] { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256, 512, 1024 }
    .ToDictionary(size => size, Png);
File.WriteAllBytes(Path.Combine(output, "Freddie.png"), images[256]);

// Windows ICONDIR with PNG frames. A zero dimension denotes 256 px.
using (var ico = new BinaryWriter(File.Create(Path.Combine(output, "Freddie.ico"))))
{
    var sizes = images.Keys.Where(s => s <= 256).ToArray();
    ico.Write((ushort)0);
    ico.Write((ushort)1);
    ico.Write((ushort)sizes.Length);
    int offset = 6 + 16 * sizes.Length;
    foreach (int size in sizes)
    {
        ico.Write((byte)(size % 256));
        ico.Write((byte)(size % 256));
        ico.Write((ushort)0);
        ico.Write((ushort)1);
        ico.Write((ushort)32);
        ico.Write(images[size].Length);
        ico.Write(offset);
        offset += images[size].Length;
    }
    foreach (int size in sizes) ico.Write(images[size]);
}

// macOS ICNS uses big-endian chunk lengths, including the eight-byte header.
using (var icns = File.Create(Path.Combine(output, "Freddie.icns")))
{
    (string Type, int Size)[] frames = [
        ("icp4",16), ("icp5",32), ("icp6",64), ("ic07",128), ("ic08",256),
        ("ic09",512), ("ic10",1024), ("ic11",32), ("ic12",64), ("ic13",256), ("ic14",512)
    ];
    void Header(string type, int bytes)
    {
        Span<byte> header = stackalloc byte[8];
        Encoding.ASCII.GetBytes(type, header);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], bytes + 8);
        icns.Write(header);
    }
    Header("icns", frames.Sum(f => images[f.Size].Length + 8));
    foreach (var (type, size) in frames)
    {
        Header(type, images[size].Length);
        icns.Write(images[size]);
    }
}
