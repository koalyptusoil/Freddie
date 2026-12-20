using Freddie.App;
using Freddie.Dsp;
using static TestAssert;

static class RackHitTests
{
    public static void Run()
    {
        var amp = new RackHitTest(RigView.AmpCab, DiModel.Bdi21, null, 0);
        Check(amp.KeyAt(new(150, 666)) == "ir-selector" && amp.KeyAt(new(544, 666)) == "ir-selector" &&
            amp.KeyAt(new(753, 671)) == "load" && (amp with { Designer = true }).KeyAt(new(544, 666)) == null,
            "the full cabinet readout opens the selector independently of Load IR and Designer");
        var pedals = amp with { View = RigView.Stompboxes };
        var overlay = pedals with { Overlay = PedalLayout.For(pedals.Di).Units.Single(u => u.Pedal.Slot == PedalSlot.Compressor).Overlay };
        Check(amp.KeyAt(new(138, 388)) == "input-jack" && pedals.KeyAt(new(138, 388)) == null &&
              amp.FindDial(new(1025, 651)) == Dial.Cabinet && pedals.FindDial(new(1025, 651)) == null,
            "amp hit regions include the faceplate offset and stay hidden on the pedalboard");
        Check(pedals.FindDial(new(69, 116)) != null && overlay.FindDial(new(69, 116)) == null &&
              pedals.KeyAt(new(915, 39)) == "routes" && overlay.KeyAt(new(915, 39)) == "overlay-close",
            "an overlay intercepts both global knob edits and background buttons");
        foreach (var model in Enum.GetValues<DiModel>())
        {
            var board = pedals with { Di = model };
            Check(PedalLayout.For(model).Dials.All(d => board.FindDial(new(d.X, d.Y)) == d),
                $"pointer and MIDI hit testing resolve the active {model} layout");
        }
    }
}
