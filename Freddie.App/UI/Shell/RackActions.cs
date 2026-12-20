using Avalonia;

namespace Freddie.App;

sealed partial class AmpWindow
{
    // Opening a menu or overlay owns its own redraw. Other actions refresh
    // the rack after handling the action or dismissing the error dialog.
    async Task Activate(Point point)
    {
        try
        {
            var key = RackHits.KeyAt(point);
            if (View == RigView.Stompboxes && key != null && ActivatePedal(key)) return;
            if (key != null && DesignerAction(key)) return;
            switch (key)
            {
                case "focus": FocusNote(PanelArt.StringAt(Targets.Notes.Length, point.X, point.Y)); break;
                case "tuning": OpenTunings(); return;
                case "new-tuning": await EditTuning(false); break;
                case "a-minus": SetReference(concertA - 1); break;
                case "a-plus": SetReference(concertA + 1); break;
                case "a-reset": SetReference(440); break;
                case "mute": tunerMuted = !tunerMuted; break;
                case "bright": sound = sound with { Bright = !sound.Bright }; break;
                case "deep": sound = sound with { Deep = !sound.Deep }; break;
                case "amp": sound = sound with { Amp = !sound.Amp }; break;
                case "cab": sound = sound with { Cab = !sound.Cab }; break;
                case "prev": Select(selectedPreset.Index - 1); break;
                case "next": Select(selectedPreset.Index + 1); break;
                case "preset": BuildPresetMenu().Open(display); return;
                case "overlay-close": SetOverlay(null); return;
                case "ir-prev": StepCabinet(-1); break;
                case "ir-next": StepCabinet(1); break;
                case "ir-selector": OpenIrSelector(); return;
                case "load": await PickCabinet(); break;
                case "reset": LoadCabinet(null); break;
                case "input-jack":
                case "routes": await Route(false); break;
                case "live":
                    if (device != null) Stop();
                    else await Route(true);
                    break;
            }
        }
        catch (Exception ex) { await Error(ex); }
        Draw();
    }
}
