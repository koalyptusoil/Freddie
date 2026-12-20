using Avalonia;
using Avalonia.Controls;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

sealed partial class AmpWindow
{
    Vector grip;
    bool designerOpen, micB, movingMic, advanced;
    internal bool Advanced => DesignerOpen && advanced;
    internal bool DesignerOpen => designerOpen && View == RigView.AmpCab && sound.Designer.Enabled;
    bool EditingB => micB && sound.Designer.Dual;
    internal ContextMenu? DesignerMenu { get; private set; }

    void CancelMicDrag()
    {
        movingMic = false;
        if (drag?.Id.StartsWith("Designer.", StringComparison.Ordinal) == true) drag = null;
    }

    void BeginMicDrag(Point point)
    {
        var d = sound.Design;
        // Pick up either existing marker, or place the selected microphone
        // directly on an empty part of the map.
        var view = new CabinetTopView(d.Box);
        double a = view.GripDistance(d.A, point);
        double b = d.Dual ? view.GripDistance(d.B, point) : double.MaxValue;
        movingMic = true;
        grip = default;
        if (Math.Min(a, b) <= 23)
        {
            if (a != b) micB = b < a;
            grip = (Vector)(point - view.Marker(EditingB ? d.B : d.A));
            Draw();
        }
        else MoveMic(point);
    }

    void MoveMic(Point point)
    {
        var d = sound.Design;
        var view = new CabinetTopView(d.Box);
        sound = sound with { Designer = EditingB
            ? d with { B = view.Place(d.B, point - grip) }
            : d with { A = view.Place(d.A, point - grip) } };
        Draw();
    }

    void DesignerChoices<T>(IEnumerable<T> choices, Func<T, string> label, Action<T> apply, bool offerOff = false)
    {
        var menu = new ContextMenu();
        foreach (var value in choices)
        {
            var item = ActionItem(label(value), () =>
            {
                if (held == null && DesignerOpen) { apply(value); Draw(); }
                return Task.CompletedTask;
            });
            item.Tag = value;
            menu.Items.Add(item);
        }
        if (offerOff && sound.Design.Dual)
            menu.Items.Add(ActionItem(Locale.Get("midi.off"), () =>
            {
                if (held == null && DesignerOpen)
                {
                    sound = sound with { Designer = sound.Design with { Dual = false } };
                    micB = false;
                    Draw();
                }
                return Task.CompletedTask;
            }));
        DesignerMenu = menu;
        menu.Open(display);
    }

    void ChooseBox(SpeakerBox box)
    {
        MicPlacement Match(MicPlacement m) => box == SpeakerBox.Faital && m.Mic == Microphone.RE20
            ? m with { Mic = Microphone.MD421 } : m;
        var d = sound.Design;
        sound = sound with { Designer = d with { Box = box, A = Match(d.A), B = Match(d.B) } };
    }

    bool DesignerAction(string key)
    {
        var d = sound.Design;
        if (key == "designer")
        {
            designerOpen = true;
            advanced = false;
            sound = sound with { Cab = sound.Cab || !d.Enabled, Designer = d with { Enabled = true } };
            Draw();
            return true;
        }
        if (!DesignerOpen) return false;
        switch (key)
        {
            case "advanced": advanced = !advanced; break;
            case "amp-back": Navigate(RigView.AmpCab); return true;
            case "ir-mode":
                if (irPath == null || File.Exists(irPath)) LoadCabinet(irPath);
                else { LoadCabinet(null); status = Locale.Get("settings.missingIr"); }
                Draw();
                return true;
            case "box-model":
                DesignerChoices(Boxes, DesignerLayout.BoxName, ChooseBox);
                return true;
            case "model-a":
            case "model-b":
                DesignerChoices(Enum.GetValues<Microphone>().Where(m => d.Box != SpeakerBox.Faital || m != Microphone.RE20),
                    DesignerLayout.MicName, mic =>
                    {
                        micB = key == "model-b";
                        var current = sound.Design;
                        sound = sound with { Designer = micB
                            ? current with { B = current.B with { Mic = mic }, Dual = true }
                            : current with { A = current.A with { Mic = mic } } };
                    }, offerOff: key == "model-b");
                return true;
            case "mic-a": micB = false; break;
            case "mic-b": micB = true; d = d with { Dual = true }; break;
            case "dual": d = d with { Dual = !d.Dual }; micB = d.Dual; break;
            case "align": d = d with { Align = !d.Align }; break;
            case "invert": d = d with { Invert = !d.Invert }; break;
            case "wall": d = d with { Wall = d.Wall == StudioWall.Felt ? StudioWall.Wood : StudioWall.Felt }; break;
            default: return false;
        }
        sound = sound with { Designer = d };
        Draw();
        return true;
    }
}
