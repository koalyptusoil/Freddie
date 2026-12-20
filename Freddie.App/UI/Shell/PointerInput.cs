using Avalonia;
using Avalonia.Input;

namespace Freddie.App;

sealed partial class AmpWindow
{
    internal EffectOverlay? Overlay { get; private set; }
    Dial? drag, hover;
    string? hot;
    double initial, startY;
    static readonly Cursor hand = new(StandardCursorType.Hand);
    static readonly Cursor adjust = new(StandardCursorType.SizeNorthSouth);
    RackHitTest RackHits => new(View, sound.Di, Overlay, tuning ? Targets.Notes.Length : 0, DesignerOpen, EditingB, Advanced);

    void AttachPointer()
    {
        display.PointerPressed += Press;
        display.PointerMoved += Move;
        display.PointerReleased += (_, e) => { movingMic = false; eqView.Drag = default; drag = null; e.Pointer.Capture(null); Draw(); };
        display.PointerCaptureLost += (_, _) => { movingMic = false; drag = null; eqView.Drag = default; };
        display.PointerExited += (_, _) => { hot = null; hover = null; eqView.Hot = default; eqView.Pointer = new(-1, -1); Draw(); };
        display.PointerWheelChanged += Wheel;
    }

    void Wheel(object? sender, PointerWheelEventArgs e)
    {
        if (held != null) return;
        var point = e.GetPosition(display);
        int direction = Math.Sign(e.Delta.Y);
        bool fine = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (eqPage && point.Y >= PanelArt.StageTop)
        {
            EqWheel(point, direction, fine);
            return;
        }
        if (RackHits.FindDial(point) is { } dial)
        {
            sound = dial.Adjust(sound, dial.Position(sound) + direction * (fine ? .002 : .015));
            Draw();
        }
    }

    void SetOverlay(EffectOverlay? panel)
    {
        Overlay = panel;
        drag = hover = null;
        hot = null;
        display.Cursor = Cursor.Default;
        Draw();
    }

    void Move(object? sender, PointerEventArgs e)
    {
        var point = e.GetPosition(display);
        if (movingMic && DesignerOpen && held == null) { MoveMic(point); return; }
        if (eqPage && drag == null && (point.Y is >= PanelArt.StageTop and < PanelArt.StageBottom || eqView.Drag.Part != EqPart.None))
        {
            hot = null; hover = null;
            EqMove(point, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            return;
        }
        if (drag != null)
        {
            double speed = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1000 : 200;
            sound = drag.Adjust(sound, initial + (startY - point.Y) / speed);
            Draw();
            return;
        }
        if (eqPage && eqView.Pointer.Y >= 0)
        {
            eqView.Pointer = new(-1, -1);
            eqView.Hot = default;
            Draw();
        }
        var key = RackHits.KeyAt(point);
        var dial = RackHits.FindDial(point);
        if (key == hot && dial == hover) return;
        hot = key; hover = dial;
        display.Cursor = dial != null ? adjust : key != null ? hand : Cursor.Default;
        Draw();
    }

    async void Press(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetPosition(display);
        int number = Overlay == null ? PanelArt.PatchAt(point) : 0;
        if (number != 0)
        {
            try { PatchClick(number, PanelArt.PatchMenuAt(point) || e.GetCurrentPoint(display).Properties.IsRightButtonPressed); }
            catch (Exception error) { await Error(error); }
            return;
        }
        if (e.GetCurrentPoint(display).Properties.IsRightButtonPressed)
        {
            if (held == null && MidiAt(point) is { } target) OpenMidiMenu(target);
            e.Handled = true;
            return;
        }
        if (!e.GetCurrentPoint(display).Properties.IsLeftButtonPressed) return;
        if (Overlay == null && ViewTab.At(point) is { } tab)
        {
            Navigate(tab.View);
            return;
        }
        if (held != null)
        {
            if (device != null && RackHits.KeyAt(point) == "live") { Stop(); Draw(); }
            return;
        }
        if (eqPage && point.Y >= PanelArt.StageTop) { EqPress(point, e); return; }
        if (DesignerOpen && RackHits.KeyAt(point) == "map")
        {
            BeginMicDrag(point);
            e.Pointer.Capture(display);
            return;
        }
        if (RackHits.FindDial(point) is { } d)
        {
            if (e.ClickCount >= 2) sound = d.Set(sound, d.Get(new()));
            else
            {
                drag = d; initial = d.Position(sound); startY = point.Y;
                e.Pointer.Capture(display);
            }
            Draw();
            return;
        }
        await Activate(point);
    }
}
