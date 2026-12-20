using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    // Fixed light above the left shoulder of the player. The dial's index
    // turns independently of the specular highlights on its face.
    const int Phosphor = 0x92E2F4, Warm = 0xFFBC62, Print = 0xE3DFD4;
    readonly SKTypeface legend = Face("BarlowCondensed-SemiBold");
    readonly SKTypeface digital = Face("ShareTechMono-Regular");
    readonly SKTypeface wide = Face("Audiowide-Regular");
    readonly SKTypeface script = Face("Lobster-Regular");
    readonly SKTypeface racing = Face("RacingSansOne-Regular");
    readonly SKPaint sampling = new() { FilterQuality = SKFilterQuality.Medium, IsAntialias = true };
    readonly SKBitmap knobCap = new(288, 288);
    readonly SKBitmap foot = new(224, 224);
    readonly SKBitmap brush = Texture(true), enamel = Texture(false);

    // Keys come only from the fixed hardware layouts. Dynamic values, names,
    // meter levels and cursor positions never enter the cache.
    readonly Dictionary<(int Width, int Height, bool Down, bool Ivory), SKBitmap> keys = new();
    readonly Dictionary<(float Radius, bool On, int Tint), SKBitmap> lights = new();
    readonly Dictionary<EffectOverlay, SKBitmap> plates = new();
    readonly Dictionary<string, SKPath> symbols = new();

    SKBitmap Stamp(int width, int height, Action paint)
    {
        var target = c;
        var bitmap = new SKBitmap(width, height);
        try
        {
            using var temp = new SKCanvas(bitmap);
            c = temp;
            c.Clear(SKColors.Transparent);
            paint();
            bitmap.SetImmutable();
            return bitmap;
        }
        catch { bitmap.Dispose(); throw; }
        finally { c = target; }
    }

    // Standalone previews don't start Avalonia's desktop host. Open the same
    // compiled assets explicitly so Skia and the dialogs share one font copy.
    static readonly Avalonia.Platform.StandardAssetLoader FontAssets = new(typeof(PanelArt).Assembly);

    static SKTypeface Face(string file)
    {
        using var input = FontAssets.Open(new Uri($"{RackTheme.FontFolder}/{file}.ttf"));
        return SKTypeface.FromStream(input) ?? throw new InvalidDataException(Locale.Format("window.invalidFont", file));
    }

    // Grains are seamless repeats. Stretch the correlation horizontally for
    // the brushed rack and keep it isotropic for cast powder-coated boxes.
    static SKBitmap Texture(bool brushed)
    {
        var bitmap = new SKBitmap(256, 256);
        var pixels = new SKColor[256 * 256];
        var random = new Random(brushed ? 233 : 121);
        for (int row = 0; row < 256; row++)
        {
            int line = random.Next(-5, 6), streak = 0;
            for (int col = 0; col < 256; col++)
            {
                if (random.Next(16) == 0) streak = random.Next(-10, 11);
                int shade = brushed ? random.Next(-5, 6) + streak + line
                                    : random.Next(-23, 18) + random.Next(-8, 9);
                pixels[row * 256 + col] = Color(shade < 0 ? 0 : 0xFFFFFF, (byte)Math.Abs(shade));
            }
        }
        bitmap.Pixels = pixels;
        bitmap.SetImmutable();
        return bitmap;
    }

    void Grain(float x, float y, float width, float height, float r, bool brushed = true, byte strength = 205)
    {
        using var shader = SKShader.CreateBitmap(brushed ? brush : enamel, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
        Fill(White, strength); p.Shader = shader;
        c.DrawRoundRect(SKRect.Create(x, y, width, height), r, r, p);
    }

    void Falloff(float x, float y, float r, int tint, byte alpha)
    {
        using var shader = SKShader.CreateRadialGradient(new SKPoint(x, y), r,
            [Color(tint, alpha), Color(tint, (byte)(alpha * .55)), Color(tint, 0)], [0, .45f, 1], SKShaderTileMode.Clamp);
        Fill(White); p.Shader = shader; c.DrawCircle(x, y, r, p);
    }

    void Shadow(float x, float y, float w, float h, float r, float blur, byte strength = 205)
    {
        Fill(0, strength);
        using var filter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur);
        p.MaskFilter = filter;
        c.DrawRoundRect(SKRect.Create(x, y, w, h), r, r, p);
        p.MaskFilter = null;
    }

    // Reflection of broad studio lights and a dark horizon on turned metal.
    void Turned(float x, float y, float radius, bool dark = false)
    {
        int[] tones = dark
            ? [40, 25, 39, 65, 51, 32, 36, 58, 81, 56, 43, 33, 47, 74, 52, 37, 40]
            : [90, 49, 193, 255, 186, 89, 56, 130, 209, 253, 156, 75, 43, 231, 255, 153, 90];
        using var shader = SKShader.CreateSweepGradient(new SKPoint(x, y), tones.Select(v =>
            new SKColor((byte)v, (byte)Math.Min(255, v + 1), (byte)Math.Min(255, v + (dark ? 4 : 1)))).ToArray(), null);
        Fill(White); p.Shader = shader;
        c.DrawCircle(x, y, radius, p);
    }

    void Lathe(float x, float y, float radius, bool dark)
    {
        Turned(x, y, radius, dark);
        Fill(0, dark ? (byte)59 : (byte)39);
        p.Style = SKPaintStyle.Stroke; p.StrokeWidth = .32f;
        for (float i = .5f; i < radius; i += .76f)
            c.DrawCircle(x, y, i, p);
    }

    void BuildControls()
    {
        using (var canvas = new SKCanvas(knobCap))
        {
            c = canvas; c.Clear(SKColors.Transparent);
            c.Translate(144, 144); c.Scale(288f / 120);
            Falloff(3, 9, 51, 0, 245);
            Shadow(-35, -29, 73, 73, 36, 3.1f, 230);
            Chrome(0, 1, 36, 0x797C7C, 0x15181A, 0x050607, 0x343437);
            Ball(0, 0, 35.2f, 0x040506);
            Chrome(0, -1, 34.6f, 0x343537, 0x050607, 0x121315, 0x070809);
            for (int j = 0; j < 56; j++)
            {
                float a = j * MathF.Tau / 56;
                int light = (int)(52 + 37 * MathF.Cos(a + .61f));
                c.Save(); c.RotateDegrees(360f * j / 56, 0, -1);
                Line(-.4f, -35, -.4f, -29, light * 0x010101, 1.35f);
                Line(.85f, -34.8f, .85f, -29, 0x020204, 1.1f);
                c.Restore();
            }
            Chrome(0, -2, 30.1f, 0x9D9EA0, 0x26292A, 0x101010, 0x020204);
            Ball(0, -2, 28.8f, 0x101112);
            Turned(0, -2, 27.7f);
            Ball(0, -2, 26.7f, 0x050708);
            Lathe(0, -2, 26, true);
            Ball(0, -2, 26, 0x080A0B, 85);
            Arc(0, -2, 25.8f, 200, 89, 0x707070, .44f);
        }
        knobCap.SetImmutable();
        using (var canvas = new SKCanvas(foot))
        {
            c = canvas; c.Clear(SKColors.Transparent); c.Translate(112, 112); c.Scale(2);
            Shadow(-34, -29, 75, 75, 38, 4);
            Ball(0, 2, 38, 0x100F0F, 190);
            Chrome(0, 0, 38, 0xF8F9F3, 0x5F5E5B, 0x08090A, 0xCDCCCA);
            Lathe(0, 0, 36.3f, false);
            Ball(0, 2, 33, 0x121213, 198);
            c.Save(); c.RotateDegrees(12);
            using var hex = new SKPath();
            int[] facets = [0xE8E6E3,0x8D8D8D,0x454447,0x333435,0xB4B5B6,0xFAFAF8];
            foreach (int color in facets)
            {
                hex.Rewind(); hex.MoveTo(-16.5f, -28.5f); hex.LineTo(16.5f, -28.5f);
                hex.LineTo(12, -20); hex.LineTo(-12, -20); hex.Close();
                Fill(color); c.DrawPath(hex, p);
                Line(-16, -28, 16, -28, 0xFFFFFF, .7f, 160);
                c.RotateDegrees(60);
            }
            c.Restore();
            Turned(0, 0, 27.6f);
            Ball(0, 0, 25, 0x070707);
            Chrome(0, 0, 22.8f, 0x0B0B0B, 0x161617, 0xB3B2AC, 0x080808);
            Turned(0, -3, 21.8f);
            Chrome(0, -6, 21.8f, 0xE6E5E3, 0xFDFCF5, 0x8F8F8D, 0x161718);
            Lathe(0, -6, 20, false);
            Ball(0, -6, 19.5f, 0xEBE7DB, 98);
            Arc(0, -6, 20, 185, 115, 0xFFFFFF, .9f);
        }
        foot.SetImmutable();
    }

    void ScaleTicks(float x, float y, float inner, float length, int ink, int count = 20)
    {
        c.Save(); c.Translate(x, y); c.RotateDegrees(-135);
        for (int j = 0; j <= count; j++)
        {
            bool major = j % (count / 4) == 0;
            Line(0, -inner, 0, -inner - length * (major ? 1 : .45f), ink,
                major ? 1.85f : 1, major ? (byte)255 : (byte)188);
            c.RotateDegrees(270f / count);
        }
        c.Restore();
    }

    void Rotary(float x, float y, float radius, float t, bool hot, int ink = Ivory, bool index = true)
    {
        float side = radius * 120 / 36;
        c.DrawBitmap(knobCap, SKRect.Create(x - side / 2, y - side / 2, side, side), sampling);
        if (hot) Arc(x, y, radius + 1, 135, 270, Warm, 1.4f);
        if (!index) return;
        c.Save(); c.Translate(x, y - radius / 18); c.RotateDegrees(-135 + 270 * t);
        float w = Math.Max(2.1f, radius * .098f);
        Line(0, -radius * .81f, 0, -radius * .35f, 0x060608, w + 1.8f);
        Line(0, -radius * .81f, 0, -radius * .35f, hot ? Warm : ink, w);
        c.Restore();
    }

    // Use the same tile on the resizable Avalonia settings windows as on
    // the Skia panel. Create it only when a desktop dialog is first opened.
    Avalonia.Media.Imaging.Bitmap? tile;
    public Avalonia.Media.IBrush Brushing
    {
        get
        {
            if (tile == null)
            {
                using var bytes = brush.Encode(SKEncodedImageFormat.Png, 100);
                using var stream = bytes.AsStream();
                tile = new(stream);
            }
            return new Avalonia.Media.ImageBrush(tile)
            {
                Opacity = .7, TileMode = Avalonia.Media.TileMode.Tile,
                DestinationRect = new Avalonia.RelativeRect(0, 0, 256, 256, Avalonia.RelativeUnit.Absolute)
            };
        }
    }

    void DisposeMaterials()
    {
        foreach (var bitmap in keys.Values) bitmap.Dispose();
        foreach (var bitmap in lights.Values) bitmap.Dispose();
        foreach (var bitmap in plates.Values) bitmap.Dispose();
        foreach (var symbol in symbols.Values) symbol.Dispose();
        tile?.Dispose();
        brush.Dispose(); enamel.Dispose(); foot.Dispose(); knobCap.Dispose(); sampling.Dispose();
        wide.Dispose(); legend.Dispose(); script.Dispose(); digital.Dispose(); racing.Dispose();
    }
}
