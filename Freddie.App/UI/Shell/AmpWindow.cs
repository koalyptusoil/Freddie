using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class AmpWindow : Window
{
    const int W = PanelArt.W, H = PanelArt.H;
    readonly PanelArt art = new();
    readonly WriteableBitmap frame = new(new PixelSize(W, H), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
    readonly Image display = new() { Width = W, Height = H };
    readonly PresetLibrary? library;
    bool closed;
    Settings sound = new();
    internal Settings ActiveSettings => sound;

    public AmpWindow() : this(config => new Worker(config), PresetLibrary.Default) { }

    internal AmpWindow(Func<ILiveAudio> openAudio) : this(_ => openAudio()) { }
    internal AmpWindow(Func<AudioConfig, ILiveAudio> factory, PresetLibrary? storage = null)
        : this(config => new AudioSession(factory(config), config, isolated: false), storage) { }

    AmpWindow(Func<AudioConfig, IAudioSession> openAudio, PresetLibrary? storage)
    {
        this.openAudio = openAudio;
        library = storage;
        audio = new(AudioConfig.PipeWire, 128, 48000);
        if (library != null) RestoreSettings(library);
        Title = Locale.Get("window.title");
        using (var logo = PanelArt.OpenLogo()) Icon = new WindowIcon(logo);
        Width = W; Height = H; MinWidth = 850; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brushes.Black;
        RequestedThemeVariant = ThemeVariant.Dark;
        display.Source = frame;
        Content = new Viewbox { Child = display, Stretch = Stretch.Uniform };
        AttachPointer();
        timer.Tick += (_, _) => RefreshAudio();
        midiTimer.Tick += (_, _) => PollMidi();
        midiNoticeTimer.Tick += (_, _) => { ShowMidiNotice(null); Draw(); };
        Opened += async (_, _) =>
        {
            RestoreMidi();
            // Invalid settings already have a recovery dialog open.
            if (library != null && pendingSettings == null) return;
            try { await Route(start: true); }
            catch (Exception ex) { if (!closed) await Error(ex); }
            Draw();
        };
        Closed += (_, _) => Shutdown();
        AttachKeyboard();
        Draw();
    }

    void Shutdown()
    {
        closed = true;
        midiNoticeTimer.Stop();
        CloseMidi();
        FlushSettings();
        Stop();
        art.Dispose();
        frame.Dispose();
    }

    Display? rendered;

    void Draw() => PaintRack(polling: false);
    void DrawAudioUpdate() => PaintRack(polling: true);

    void PaintRack(bool polling)
    {
        if (closed) return;
        TrackCabinet();
        PublishControls();
        TrackSettings();
        var data = CurrentDisplay();
        // User interaction always repaints. Only a timer poll may reuse
        // pixels, and only while the rest of the display remains unchanged.
        bool meters = polling && rendered != null && PanelArt.CanUpdateMeters(rendered, data);
        if (meters && rendered == data) return;
        using (var fb = frame.Lock())
        using (var surface = SKSurface.Create(new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Premul), fb.Address, fb.RowBytes))
        {
            if (meters) art.DrawMeters(surface.Canvas, data);
            else art.Draw(surface.Canvas, data);
        }
        rendered = data;
        display.InvalidateVisual();
    }

    Display CurrentDisplay()
    {
        bool muted = tuning && tunerMuted;
        eqView.Rate = device?.Ports.Rate ?? audio.Rate;
        return new Display(
            Sound: sound, Preset: (selectedPreset.CustomName ?? FactoryLabels.Preset(selectedPreset.Index)) + (selectedPreset.Modified(sound, irPath) ? "  *" : ""),
            Cabinet: CurrentCabinetLabel(),
            Status: status, Format: format, Live: device != null,
            In: stats.InputPeak, Out: muted ? 0 : stats.OutputPeak, Reduction: stats.Reduction,
            Hover: drag ?? hover, Hot: hot,
            Tuner: tuning ? new TunerView(Targets, concertA, tunerMuted, readings, FocusString, selectedString >= 0) : null,
            View: View, Eq: eqPage ? eqView : null, LimiterLight: stats.LimiterLight && !muted,
            Patches: patches, PatchWaves: patchWaves, Slot: slot, Holding: held != null,
            Overlay: Overlay, ReductionPeak: stats.ReductionPeak, MidiHint: MidiHint(), MidiNotice: midiNotice, Designer: DesignerOpen, MicB: EditingB, Building: PendingCabinet, Advanced: Advanced);
    }
}
