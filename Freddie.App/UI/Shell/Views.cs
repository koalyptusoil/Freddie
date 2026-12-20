using Avalonia;
using Avalonia.Input;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

enum RigView { Tuner, Stompboxes, AmpCab, Post }

sealed record ViewTab(RigView View, string Label, Key Shortcut, string Icon)
{
    public const int Width = 162, Top = 92, Height = 48;
    public string HitKey { get; } = $"view-{View}";
    public int Left => 276 + (int)View * Width;
    public static readonly ViewTab[] All =
    [
        new(RigView.Tuner, Locale.Get("view.tuner"), Key.T, "M -6 -10 V -2 A 6 6 0 0 0 6 -2 V -10 M 0 4 V 10"),
        new(RigView.Stompboxes, Locale.Get("view.stompboxes"), Key.S, "M -8 -11 H 8 V 11 H -8 Z M -4 -6 H -3 M 3 -6 H 4 M -3 5 H 3"),
        new(RigView.AmpCab, Locale.Get("view.ampCab"), Key.A, "M -11 -9 H 11 V 8 H -11 Z M -10 -1 H 10 M -7 -5 H -6 M -1 -5 H 0 M 5 -5 H 6 M -7 9 V 10 M 7 9 V 10"),
        new(RigView.Post, Locale.Get("view.post"), Key.E, "M -10 7 V -1 M -5 7 V -7 M 0 7 V 0 M 5 7 V -3 M 10 7 V -9")
    ];

    public static ViewTab? At(Point p) => p.Y is >= Top and < Top + Height
        ? All.FirstOrDefault(tab => p.X >= tab.Left && p.X < tab.Left + Width) : null;
}

sealed partial class AmpWindow
{
    internal RigView View { get; private set; } = RigView.AmpCab;
    RigView beforeTuner = RigView.AmpCab;
    bool tuning => View == RigView.Tuner;
    bool eqPage => View == RigView.Post;
    readonly HashSet<Key> pressed = new();

    bool escapeDown;

    void AttachKeyboard()
    {
        KeyUp += HandleKeyUp;
        Deactivated += (_, _) => { pressed.Clear(); escapeDown = false; downKeys = 0; ReleasePatch(); };
        KeyDown += HandleKeyDown;
    }

    void HandleKeyUp(object? sender, KeyEventArgs e)
    {
        int key = PatchKey(e);
        if (key != 0) { downKeys &= ~(1 << key); ReleasePatch(key); e.Handled = true; }
        pressed.Remove(e.Key);
        if (e.Key == Key.Escape) escapeDown = false;
    }

    void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        int key = PatchKey(e);
        if (key != 0)
        {
            try { PatchDown(e, key); }
            catch (IOException error) { Stop(); status = error.Message; Draw(); }
            catch (Exception error) when (PresetLibrary.IsFileError(error)) { _ = Error(error); }
            return;
        }
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (escapeDown) return;
            escapeDown = true;
            if (Overlay != null) SetOverlay(null);
            else if (Advanced) { advanced = false; Draw(); }
            else if (DesignerOpen) Navigate(RigView.AmpCab);
            else { Stop(); Draw(); }
            return;
        }
        if (Overlay != null)
        {
            e.Handled = true;
            return;
        }
        Shortcut(e);
    }

    void Navigate(RigView next)
    {
        if (next == RigView.Tuner && !tuning)
        {
            beforeTuner = View;
            tunerMuted = true;
        }
        if (tuning != (next == RigView.Tuner))
        {
            RefreshTuner();
            timer.Interval = next == RigView.Tuner
                ? TimeSpan.FromMilliseconds(PolyphonicTuner.MeasurementMilliseconds)
                : MeterInterval;
        }
        designerOpen = movingMic = false;
        View = next;
        eqView.Hot = eqView.Drag = default;
        eqView.Pointer = new(-1, -1);
        SetOverlay(null);
    }

    void Shortcut(KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None) return;
        var tab = ViewTab.All.FirstOrDefault(t => t.Shortcut == e.Key);
        if (tab == null && e.Key != Key.B) return;
        e.Handled = true;
        if (!pressed.Add(e.Key)) return;
        if (tab != null)
        {
            Navigate(tab.View == View ? View switch
            {
                RigView.Tuner => beforeTuner,
                RigView.Post => RigView.AmpCab,
                _ => View
            } : tab.View);
        }
        else if (held == null) { Stomp(); Draw(); }
    }
}
