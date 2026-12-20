using Avalonia;
using Freddie.App;
using Freddie.Dsp;
using SkiaSharp;
using static TestAssert;

static class PedalLayoutTests
{
    public static void Run()
    {
        PedalSlot[] order = [.. PedalOrder.Input, .. PedalOrder.Preamp];
        Check(order.Length == Enum.GetValues<PedalSlot>().Length && order.Distinct().Count() == order.Length,
            "each DSP pedal slot has one position");
        foreach (var model in Enum.GetValues<DiModel>())
        {
            var board = PedalLayout.For(model);
            var sound = new Settings { Di = model };
            Check(board.Units.Select(u => u.Pedal.Slot).SequenceEqual(order) &&
                  board.Units.Select(u => u.Pedal.Key).Distinct().Count() == order.Length,
                $"{model} faceplates follow DSP order and have unique switches");
            foreach (var unit in board.Units)
            {
                var pedal = unit.Pedal;
                var toggled = pedal.Toggle(sound);
                var controls = unit.Overlay?.Dials ?? unit.Knobs;
                Check(pedal.Enabled(sound) != pedal.Enabled(toggled) && pedal.Toggle(toggled) == sound &&
                      board.ActionFor(pedal.Key)!.Hint(sound) != board.ActionFor(pedal.Key)!.Hint(toggled) &&
                      controls.All(d => d.Enabled(toggled) == pedal.Enabled(toggled)) &&
                      controls.All(d => MidiTarget.All[d.Id].Knob!.Adjust(sound, .7) == d.Adjust(sound, .7)) &&
                      unit.Knobs.All(d => controls.Any(c => c.Id == d.Id && c.Adjust(sound, .3) == d.Adjust(sound, .3))),
                    $"{pedal.Name} switch, gear, knobs and MIDI share bindings");
            }
        }
        WiderBoard();
    }

    // Exercise an additional compact pedal without registering a fake production effect.
    sealed class TestPedal() : PedalDefinition((PedalSlot)100, "test", "Extra",
        new(0xE0D0D0, 0x342723, 0x221212),
        [new Dial("Test.Level", "LEVEL", -24, 24, s => s.Input, (s, v) => s with { Input = v })])
    {
        public override bool Enabled(Settings s) => s.Deep;
        public override Settings Toggle(Settings s) => s with { Deep = !s.Deep };
        public override string SwitchHint(Settings s) => s.Deep ? "Off" : "On";
        public override string SettingsHint => "Edit";
    }

    static void WiderBoard()
    {
        var extra = new TestPedal();
        var midi = MidiTarget.Build([.. PedalLayout.Definitions, extra]);
        PedalLayout Extend(DiModel model) => new([.. PedalLayout.For(model).Units.Select(u => u.Pedal), extra]);
        var board = Extend(DiModel.MeowglassBsebby);
        var last = board.Units[^1];
        Point At(int x, int y) => board.ToRack(new Rect(x, y, 0, 0)).TopLeft;
        var foot = At(last.X, 594);
        Check(board.Scale < 1 && foot.X < PanelArt.W && board.KeyAt(foot) == extra.Key &&
              board.KeyAt(At(last.GearX, 272)) == last.GearKey &&
              board.ActionFor(last.GearKey!)?.Overlay == last.Overlay &&
              board.Dials.All(d => board.FindDial(At(d.X, d.Y)) == d) &&
              midi[last.Knobs[0].Id].Knob == extra.Controls[0] &&
              board.KeyAt(board.ToRack(DiChoice.Model.Bounds(board.Di.X)).Center) == DiChoice.Model.Key,
            "fifth pedal scales with pointer, gear, DI selector and MIDI targets");

        using var art = new PanelArt(Extend);
        using var frame = new SKBitmap(PanelArt.W, PanelArt.H);
        using var reference = new SKBitmap(PanelArt.W, PanelArt.H);
        using var canvas = new SKCanvas(frame);
        using var full = new SKCanvas(reference);
        var initial = new Display(new() { Di = DiModel.MeowglassBsebby }, "", CabinetLabel.Studio, "", "", View: RigView.Stompboxes);
        art.Draw(canvas, initial);
        var changed = initial with { Sound = extra.Toggle(initial.Sound), Reduction = 13, ReductionPeak = 16 };
        art.Draw(full, changed);
        var lamp = At(last.X, 535);
        Check(frame.GetPixel((int)lamp.X, (int)lamp.Y) != reference.GetPixel((int)lamp.X, (int)lamp.Y),
            "fifth switch lights at its scaled rack position");
        art.Draw(canvas, initial with { Sound = changed.Sound });
        art.DrawMeters(canvas, changed);
        Check(reference.GetPixelSpan().SequenceEqual(frame.GetPixelSpan()), "scaled pedal meters match a full redraw");
    }
}
