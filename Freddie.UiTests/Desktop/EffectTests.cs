using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Freddie.App;
using Freddie.Dsp;
using static DesktopInput;
using static TestAssert;

sealed class EffectTests(DesktopRig rig, TestArtifacts output)
{
    readonly AmpWindow win = rig.Window;
    readonly MockAudio audio = rig.Audio;

    public EqSettings VerifyEqualizer()
    {
        Click(win, PostTab);
        Check(!win.ActiveSettings.Eq.Enabled, "opening post EQ leaves the tone unchanged");
        Click(win, new(55, 476));
        Click(win, new(847, 617));
        DragEq(1, 83, 5);
        DragEq(2, 235, -6);
        DragEq(4, 1050, 3.5);
        DragEq(6, 4380, -3.5);
        var eqState = win.ActiveSettings.Eq;
        Check(eqState.Enabled && eqState.Band1.Enabled && eqState.Band8.Enabled && eqState.Band3.Hz == 235 && eqState.Band3.Gain == -6,
            "post EQ menu, cut switches and graph drag");
        win.MouseWheel(new Point(new EqView().X(235), EqView.Y(-6)), new Vector(0, 1), RawInputModifiers.None);
        Pump();
        Check(win.ActiveSettings.Eq.Band3.Q > 1, "wheel over graph changes Q");
        Click(win, new(1140, 609));
        Check(win.ActiveSettings.Eq.Trim < -2, "output fader changes EQ trim");
        audio.Pull();
        WaitForMeter();
        win.MouseMove(new Point(503, 270)); Pump();
        TestArtifacts.Capture(win, output.Equalizer);
        if (output.Tone != null) new PresetLibrary(Path.GetDirectoryName(Path.GetFullPath(output.Tone))!).SaveTone(output.Tone, win.ActiveSettings, null);
        Click(win, new(51, 185));
        Check(!win.ActiveSettings.Eq.Enabled && win.ActiveSettings.Eq.Band3.Gain == -6, "bypass retains EQ edits");
        Click(win, new(1120, 185));
        Check(win.ActiveSettings.Eq == new EqSettings(), "reset returns EQ to flat");
        return eqState;
    }

    void DragEq(int i, double hz, double gain)
    {
        var graph = new EqView();
        var b = win.ActiveSettings.Eq[i];
        var here = new Point(graph.X(b.Hz), EqView.NodeY(b));
        var there = new Point(graph.X(hz), EqView.Y(gain));
        win.MouseMove(here);
        win.MouseDown(here, MouseButton.Left);
        win.MouseMove(there, RawInputModifiers.LeftMouseButton);
        win.MouseUp(there, MouseButton.Left);
        Pump();
    }

    public void VerifyDi()
    {
        Click(win, StompTab);
        Click(win, new(481, 594));
        Check(win.ActiveSettings.Bdi, "foot switch engages BDI");
        win.MouseDown(new Point(611, 457), MouseButton.Left);
        win.MouseMove(new Point(611, 411), RawInputModifiers.LeftMouseButton);
        win.MouseUp(new Point(611, 411), MouseButton.Left);
        win.MouseMove(new Point(989, 343));
        Pump();
        Check(win.ActiveSettings.BdiDrive > .6 && !win.ActiveSettings.Drive, "stompbox drive is independent of rack drive");
        TestArtifacts.Capture(win, output.Pedals);
        Click(win, AmpTab);
        Check(win.ActiveSettings.Bdi, "pedal stays active in amp view");
        win.KeyPressQwerty(PhysicalKey.B, RawInputModifiers.None);
        win.KeyReleaseQwerty(PhysicalKey.B, RawInputModifiers.None);
        Pump();
        Check(!win.ActiveSettings.Bdi, "B bypasses stompbox from amp view");
    }

    public void VerifyDrive(float[] clean)
    {
        Click(win, new(1060, 594));
        Click(win, new(1134, 272));
        Check(win.Overlay?.Pedal.Slot == PedalSlot.Drive, "drive gear opens Drive, Tone and Blend");
        var dirt = win.ActiveSettings.Dirt;
        win.MouseDown(new Point(460, 430), MouseButton.Left);
        win.MouseMove(new Point(460, 367), RawInputModifiers.LeftMouseButton);
        win.MouseUp(new Point(460, 367), MouseButton.Left);
        Pump();
        Check(win.ActiveSettings.Dirt > dirt, "drive knob changes saturation");
        TestArtifacts.Capture(win, output.Drive);
        KeyPress(win, PhysicalKey.Escape);
        Click(win, new(1105, 37));
        Check(!audio.Running, "live monitoring stops");
        Click(win, new(1105, 37));
        Check(audio.Running && audio.Input == "bass" && !win.OwnedWindows.Any(), "Start reuses the selected input after Stop");
        Check(!audio.Pull().SequenceEqual(clean), "drive toggle and drag change the live signal");
    }

    public void VerifyDynamics()
    {
        Click(win, StompTab);
        var original = win.ActiveSettings;
        var opensBeforeOverlay = rig.Opens;
        audio.Process(Enumerable.Repeat(.5f, 9600).ToArray());
        var steady = Enumerable.Repeat(.18f, 128).ToArray();
        for (int i = 0; i < 55; i++) { Array.Fill(steady, .18f); audio.Process(steady); }
        WaitForMeter(); Pump();
        bool Amber(int x, int y)
        {
            var color = Pixel(win, x, y);
            return color.Red > 220 && color.Green > 110 && color.Blue < 120;
        }
        Check(Amber(841, 494), "pedal GR meter responds to live compressor gain reduction");
        Click(win, new(896, 272));
        Check(win.Overlay?.Pedal.Slot == PedalSlot.Compressor && !win.OwnedWindows.Any() && original == win.ActiveSettings, "compressor gear opens the in-panel overlay without toggling bypass");
        Check(Amber(912, 355) && !Amber(455, 355), "expanded gain reduction meter lights from right to left");
        TestArtifacts.Capture(win, output.Compressor);
        Click(win, new(810, 278));
        Check(!win.ActiveSettings.Comp && !Amber(912, 355), "overlay bypass clears the reduction meter immediately");
        Click(win, new(810, 278));
        win.MouseDown(new Point(600, 479), MouseButton.Left);
        win.MouseMove(new Point(600, 430), RawInputModifiers.LeftMouseButton);
        win.MouseUp(new Point(600, 430), MouseButton.Left);
        win.MouseWheel(new Point(740, 479), new Vector(0, 1), RawInputModifiers.Shift);
        Pump();
        var dynamics = win.ActiveSettings;
        Check(dynamics.Attack > original.Attack && dynamics.Recovery > original.Recovery && dynamics.Recovery < original.Recovery * 1.02,
            "attack drag and fine release wheel edit compressor timing");
        win.MouseWheel(new Point(69, 116), new Vector(0, -1), RawInputModifiers.None);
        Pump();
        Check(win.ActiveSettings == dynamics, "overlay blocks wheel changes on the underlying rack");
        KeyPress(win, PhysicalKey.Escape);
        Check(win.Overlay == null && audio.Running && rig.Opens == opensBeforeOverlay && win.ActiveSettings == dynamics,
            "Escape dismisses the overlay while keeping edits and the running stream");
        Click(win, new(214, 272));
        Check(win.Overlay?.Pedal.Slot == PedalSlot.Gate, "noise gate gear opens its own controls");
        win.MouseWheel(new Point(600, 430), new Vector(0, 1), RawInputModifiers.None);
        Pump();
        Check(win.ActiveSettings.Hold > original.Hold && win.ActiveSettings.Attack == dynamics.Attack, "gate hold knob edits only gate hold");
        TestArtifacts.Capture(win, output.Gate);
        Click(win, new(794, 327));
        Check(win.Overlay == null, "overlay close control");
        VerifyScaledControls(dynamics);
    }

    void VerifyScaledControls(Settings dynamics)
    {
        win.Width = 960; win.Height = 675.2;
        WaitForMeter(); Pump();
        var beforeScaleNav = win.ActiveSettings;
        Click(win, PostTab * .8);
        Check(win.View == RigView.Post, "scaled Post tab opens EQ");
        Click(win, StompTab * .8);
        Check(win.View == RigView.Stompboxes && win.ActiveSettings == beforeScaleNav, "scaled mode tabs preserve the sound");
        TestArtifacts.Capture(win, output.Scaled);
        Click(win, new(896 * .8, 272 * .8));
        Check(win.Overlay?.Pedal.Slot == PedalSlot.Compressor, "scaled gear hit region follows the rack");
        var makeupBefore = win.ActiveSettings.Makeup;
        win.MouseWheel(new Point(880 * .8, 479 * .8), new Vector(0, 1), RawInputModifiers.None);
        Pump();
        Check(win.ActiveSettings.Makeup > makeupBefore, "scaled overlay knob edits the same parameter as its rack control");
        Click(win, new(1065 * .8, 304 * .8));
        Check(win.Overlay == null && win.ActiveSettings.Amp == dynamics.Amp, "outside click dismisses without activating the control underneath");
    }
}
