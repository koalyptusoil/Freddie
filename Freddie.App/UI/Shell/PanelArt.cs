using Freddie.Localization;
using SkiaSharp;
using Freddie.Dsp;

namespace Freddie.App;

record Display(Settings Sound, string Preset, CabinetLabel Cabinet, string Status,
    string Format, bool Live = false, float In = 0, float Out = 0,
    float Reduction = 0, Dial? Hover = null, string? Hot = null, TunerView? Tuner = null, RigView View = RigView.AmpCab, EqView? Eq = null,
    bool LimiterLight = false, LivePatch?[]? Patches = null, float[]?[]? PatchWaves = null, int Slot = 0, bool Holding = false,
    EffectOverlay? Overlay = null, float ReductionPeak = 0, string? MidiHint = null, string? MidiNotice = null,
    bool Designer = false, bool MicB = false, bool Building = false, bool Advanced = false);

sealed partial class PanelArt : IDisposable
{
    public const int W = 1200, H = 844, StageTop = 158, StageBottom = 739, AmpOffset = StageTop - 74;
    const int Blue = 0x81BEFF;
    const int White = 0xF1EFE9, Dim = 0x989CA1, Gold = 0xFFAC54, Edge = 0x353639;
    readonly SKPaint p = new() { IsAntialias = true };
    readonly SKTypeface regular = Face("LiberationSans-Regular");
    readonly SKTypeface bold = Face("LiberationSans-Bold");
    readonly SKBitmap background = new(W, H);
    SKCanvas c = null!;
    static SKColor Color(int rgb, byte a = 255) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, a);

    public PanelArt() : this(PedalLayout.For) { }

    internal PanelArt(Func<DiModel, PedalLayout> layout)
    {
        BuildControls();
        using var canvas = new SKCanvas(background);
        c = canvas;
        c.Clear(Color(0x0F1012));

        c.Save();
        c.Translate(0, AmpOffset);
        Hardware();
        c.Restore();
        CabinetPlate();
        RackCase();
        BuildTuner();
        BuildEqualizer();
        foreach (var model in Enum.GetValues<DiModel>()) DrawBoard(model, layout(model));

        // These layers are complete. Skia can reuse their pixel data for
        // the entire window lifetime, including clipped meter repaints.
        background.SetImmutable();
        eqCase.SetImmutable();
        tunerCase.SetImmutable();
    }

    public SKBitmap Preview()
    {
        var bmp = new SKBitmap(W, H);
        using var canvas = new SKCanvas(bmp);
        Draw(canvas, new(new(), Locale.Get("preset.studioClean"), CabinetLabel.Studio,
            Locale.Get("status.standby"), Locale.Get("status.offline")));
        return bmp;
    }

    void Fill(int color, byte alpha = 255)
    {
        p.Shader = null; p.Style = SKPaintStyle.Fill; p.Color = Color(color, alpha);
    }
    void Box(float x, float y, float w, float h, float r, int color, byte alpha = 255)
    {
        Fill(color, alpha); c.DrawRoundRect(new SKRect(x, y, x + w, y + h), r, r, p);
    }
    void Gradient(float x, float y, float w, float h, float r, params int[] colors)
    {
        using var shader = SKShader.CreateLinearGradient(new(x, y), new(x, y + h),
            colors.Select(z => Color(z)).ToArray(), null, SKShaderTileMode.Clamp);
        Fill(White); p.Shader = shader; c.DrawRoundRect(new SKRect(x, y, x + w, y + h), r, r, p);
    }
    void Ball(float x, float y, float r, int color, byte alpha = 255)
    {
        Fill(color, alpha); c.DrawCircle(x, y, r, p);
    }
    void Chrome(float x, float y, float r, params int[] colors)
    {
        using var shader = SKShader.CreateLinearGradient(new(x - r * .42f, y - r), new(x + r * .42f, y + r),
            colors.Select(z => Color(z)).ToArray(), null, SKShaderTileMode.Clamp);
        Fill(White); p.Shader = shader; c.DrawCircle(x, y, r, p);
    }
    void Line(float x, float y, float u, float v, int color, float width = 1, byte alpha = 255)
    {
        Fill(color, alpha); p.StrokeWidth = width; p.StrokeCap = SKStrokeCap.Round;
        c.DrawLine(x, y, u, v, p);
    }
    void Text(string text, float x, float y, float size, int color = White, bool heavy = true,
        SKTextAlign align = SKTextAlign.Center, SKTypeface? face = null, float max = 1000, float fit = 0)
    {
        Fill(color); p.TextSize = size; p.Typeface = face ?? (heavy ? bold : regular); p.TextAlign = align;
        if (face == digital && max < 1000 && !digital.ContainsGlyphs(text)) p.Typeface = regular;
        // Keep printed labels inside their hardware controls. Dynamic names still use ellipsis.
        if (fit > 0 && text.Length * size > fit)
        {
            float width = p.MeasureText(text);
            if (width > fit)
            {
                size *= fit / width;
                p.TextSize = size;
            }
        }
        if (max < 1000)
            while (text.Length > 4 && p.MeasureText(text) > max) text = text[..^2] + "…";
        c.DrawText(text, x, y + size * .35f, p);
    }
    void Arc(float x, float y, float r, float start, float span, int color, float width)
    {
        Fill(color); p.Style = SKPaintStyle.Stroke; p.StrokeWidth = width;
        p.StrokeCap = SKStrokeCap.Round;
        c.DrawArc(new SKRect(x - r, y - r, x + r, y + r), start, span, false, p);
    }
    void Icon(string path, float x, float y, int color, float w = 2)
    {
        if (!symbols.TryGetValue(path, out var shape))
            symbols[path] = shape = SKPath.ParseSvgPathData(path);
        Fill(color); p.StrokeWidth = w; p.Style = SKPaintStyle.Stroke; p.StrokeCap = SKStrokeCap.Round;
        p.StrokeJoin = SKStrokeJoin.Round; c.Save(); c.Translate(x, y); c.DrawPath(shape, p); c.Restore();
    }

    internal static Stream OpenLogo() => typeof(PanelArt).Assembly.GetManifestResourceStream("Freddie.png")
        ?? throw new InvalidOperationException(Locale.Get("window.missingLogo"));

    void Logo()
    {
        using var stream = OpenLogo();
        using var badge = SKBitmap.Decode(stream);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium };
        c.DrawBitmap(badge, SKRect.Create(30, 11, 52, 52), paint);
        Text(Locale.Get("window.brand"), 96, 28, 27, 0x111213, align: SKTextAlign.Left, face: wide);
        Text(Locale.Get("window.brand"), 96, 27, 27, Ivory, align: SKTextAlign.Left, face: wide);
        Text(Locale.Get("window.tagline"), 98, 51, 12.5f, Print, align: SKTextAlign.Left, face: legend, fit: 176);
    }

    public void Draw(SKCanvas canvas, Display d)
    {
        c = canvas;
        c.DrawBitmap(background, 0, 0);
        var s = d.Sound;
        bool tuning = d.Tuner != null;
        RackHeader(d);
        var hoveredTab = ViewTab.All.FirstOrDefault(tab => d.Hot == tab.HitKey);
        switch (d.View)
        {
            case RigView.Tuner: TunerPanel(d.Tuner!, d); break;
            case RigView.Stompboxes: PedalPanel(d); break;
            case RigView.Post: DrawEq(d, d.Eq!); break;
            case RigView.AmpCab when d.Designer: DesignerPanel(d); break;
            case RigView.AmpCab: AmpCab(d); break;
        }
        PatchStrip(d);
        Jewel(39, 828, 3.4f, d.Live, 0x83E69B);
        Text(d.Status, 53, 827, 12, Dim, false, SKTextAlign.Left, max: 335);
        string center = d.Hot switch
        {
            _ when d.Hot?.StartsWith("patch") == true => PatchHint(),
            "tuning" => Locale.Get("hint.tuning"),
            "new-tuning" => Locale.Get("hint.newTuning"),
            "focus" => d.Tuner?.Pinned == true ? Locale.Get("hint.unpin") : Locale.Get("hint.pin"),
            { } key when d.View == RigView.Stompboxes && boards[s.Di].Layout.ActionFor(key)?.Hint(s) is { } hint => hint,
            "input-jack" => Locale.Get("audio.title"),
            "advanced" => Locale.Get("designer.gear"),
            "map" => Locale.Get("designer.hint"),
            "ir-selector" => Locale.Format("hint.chooseIr", d.Cabinet.Name),
            "ir-prev" => Locale.Get("hint.previousCabinet"),
            "ir-next" => Locale.Get("hint.nextCabinet"),
            "reset" => Locale.Get("hint.resetCabinet"),
            "amp" => s.Amp ? Locale.Get("hint.bypassAmp") : Locale.Get("hint.enableAmp"),
            "cab" when s.Amp => s.Cab ? Locale.Get("hint.soloDi") : Locale.Get("hint.restoreCab"),
            _ when d.Hover == Dial.Cabinet && s.Amp && s.Cab =>
                Locale.Format("hint.cabMix", Locale.Format("value.percent", (1 - s.Mix) * 100), Dial.Cabinet.Text(s)),
            _ when d.Hover == Dial.InputGain && d.Live =>
                Locale.Format("hint.input", Dial.InputGain.Text(s), d.In * SignalChain.VoltsPerFullScale),
            _ when d.Hover is { } h => Locale.Format("hint.dial", h.Label, h.Text(s)),
            _ when hoveredTab is { } tab => Locale.Format("hint.tab", tab.Label, tab.Shortcut),
            _ when d.View == RigView.Post => Locale.Get("hint.eq"),
            _ when tuning && !d.Live => Locale.Get("hint.start"),
            _ => ""
        };
        if (d.MidiHint != null) center = center.Length == 0 ? d.MidiHint : Locale.Format("hint.midi", center, d.MidiHint);
        if (d.MidiNotice == null) Text(center, 568, 827, 12, Blue, false, max: 315);
        Text(d.Format, 1165, 827, 13, 0xA2C0C0, false, SKTextAlign.Right, digital, max: 455);
        if (d.Overlay is { } panel) DrawEffectOverlay(d, panel);
        if (d.MidiNotice != null) Text(d.MidiNotice, 568, 827, 12, Gold, false, max: 315);
    }

    void CabinetPlate()
    {
        Fascia(0, 565, W, 174);
        foreach (int x in new[] { 16, 1184 })
            foreach (int y in new[] { 582, 721 }) Screw(x, y, 6);
        var selector = Hit.IrSelector;
        Readout(selector.X, selector.Y, selector.Width, selector.Height);
        Line(936, 601, 936, 702, 0x171819);
        Line(937, 601, 937, 702, 0x5C5D5D);
        ScaleTicks(1025, 651, 40, 6, Print);
        Text(Locale.Get("cabinet.mix"), 1116, 635, 17, Print, face: legend);
    }

    void AmpCab(Display d)
    {
        var s = d.Sound;
        c.Save();
        c.Translate(0, AmpOffset);
        PushSwitch(460, 224, s.Bright, d.Hot == "bright");
        PushSwitch(728, 224, s.Deep, d.Hot == "deep");
        PushSwitch(1065, 304, s.Amp, d.Hot == "amp", 22);
        if (d.Hot == "input-jack") Arc(138, 304, 35, 0, 360, Blue, 2);
        foreach (var dial in Dial.Amp) AmpDial(dial, d);
        c.Restore();

        CabinetSelector(d);
        Keycap(690, 610, 135, 37, d.Hot == "designer", s.Designer.Enabled);
        Jewel(707, 628, 4, s.Designer.Enabled, Phosphor);
        Text(Locale.Get("designer.title"), 766, 628, 16, s.Designer.Enabled ? Phosphor : Print, face: legend, fit: 101);
        Keycap(690, 654, 135, 37, d.Hot == "load");
        Icon("M -9 -7 H -3 L 0 -4 H 10 V 8 H -9 Z M -9 -2 H 10", 709, 671, Print, 1.7f);
        Text(Locale.Get("cabinet.load"), 766, 671, 17, Print, face: legend, fit: 76);
        Keycap(851, 629, 49, 46, d.Hot == "reset");
        Arc(875, 650, 9, 215, 289, Print, 2);
        Icon("M -10 -8 V -4 H -4", 875, 650, Print, 2);
        RackKnob(Dial.Cabinet, d);
        Text(Dial.Cabinet.Text(s), 1116, 662, 18, s.Cab ? Phosphor : Dim, face: digital);
    }

    void LimitLamp(float x, float y, bool active)
    {
        if (active) Box(x - 20, y - 12, 40, 24, 7, 0xFF3029, 55);
        Box(x - 16, y - 8, 32, 16, 4, active ? 0xF33234 : 0x303236);
        Text(Locale.Get("rack.limiter"), x, y, 10, active ? 0xFFFFFF : 0x919398, fit: 30);
        Box(x - 16, y + 12, 32, 4, 1, active ? 0xFF423B : 0x4D292C);
    }

    public void Dispose()
    {
        designerPlate?.Dispose();
        DisposeMaterials();
        tunerCase.Dispose(); eqCase.Dispose();
        foreach (var board in boards.Values) board.Plate.Dispose();
        background.Dispose(); p.Dispose(); regular.Dispose(); bold.Dispose();
    }
}
