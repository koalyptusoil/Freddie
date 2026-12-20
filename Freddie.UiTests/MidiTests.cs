using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Freddie.App;
using Freddie.Audio;
using Freddie.Dsp;
using static DesktopInput;
using static TestAssert;

static class MidiTests
{
    sealed class Controller : IMidiInput
    {
        public MidiInbox Inbox = null!;
        public bool Open;
        public IMidiInput Connect(MidiInbox inbox) { Inbox = inbox; Open = true; return this; }
        public void Dispose() => Open = false;
    }

    public static void Run(string? pictures = null)
    {
        var temp = Directory.CreateTempSubdirectory("Freddie-midi-");
        try { Exercise(new PresetLibrary(temp.FullName), pictures); }
        finally { temp.Delete(true); }
    }

    static void Exercise(PresetLibrary files, string? pictures)
    {
        foreach (var target in MidiTarget.All.Values)
        {
            foreach (int value in new[] { 0, 1, 64, 126, 127 })
            {
                var control = new MidiControl(new MidiBinding(target.Id, 1, 11));
                var settings = control.Move(new(), new(), value);
                settings.Validate();
            }
        }
        Check(MidiTarget.All.Count == 58 + DesignerLayout.All.Length && Enum.GetValues<DiModel>().SelectMany(model => PedalLayout.For(model).Dials).All(d => MidiTarget.All.ContainsKey(d.Id)),
            "every knob and post trim has a stable MIDI target and valid range");
        var pickup = new MidiControl(new MidiBinding("Input", 1, 7, Pickup: true));
        var initial = new Settings();
        Check(pickup.Move(initial, new(), 10) == initial && pickup.Move(initial, new(), 70).Input > 0 &&
            pickup.Move(initial with { Input = 24 }, new(), 71).Input == 24, "pickup catches a crossing and rearms on a changed preset");

        var hardware = new Controller();
        var audio = new MockAudio();
        int opens = 0;
        MidiSource[] Ports() => [new("Expression controller", hardware.Connect)];
        AmpWindow Open(bool connected = true)
        {
            var w = new AmpWindow(_ => { opens++; return audio; }, files)
            {
                MidiSources = connected ? Ports : () => []
            };
            w.Show(); Pump();
            if (!audio.Running) CancelStartup(w);
            return w;
        }
        var win = Open();
        void Save(TopLevel popup, string name)
        {
            if (pictures != null) popup.CaptureRenderedFrame()!.Save(Path.Combine(pictures, name + ".png"));
        }
        void Menu(Point location, string caption, bool capture = false)
        {
            Click(win, location, MouseButton.Right);
            var menu = win.MidiMenu ?? throw new Exception($"No MIDI menu for {location}");
            var item = menu.Items.OfType<MenuItem>().Single(m => m.Header as string == caption);
            var popup = TopLevel.GetTopLevel(menu)!;
            if (capture) Save(popup, "midi-menu");
            Click(popup, item.TranslatePoint(new Point(50, 13), popup)!.Value);
        }
        Window Editor() => win.OwnedWindows.Single();
        T Field<T>(string name) where T : Control => Editor().GetVisualDescendants().OfType<T>().Single(b => b.Name == name);
        void Confirm()
        {
            Pump();
            Click(Editor(), Field<Button>("ApplySettings").TranslatePoint(new Point(10, 10), Editor())!.Value);
        }
        void Send(int ch, int cc, int value)
        {
            hardware.Inbox.Receive(0xb0 + ch - 1, cc, value);
            win.PollMidi(); Pump();
        }
        void Choose(Point at, string label)
        {
            Click(win, at);
            var menu = win.DiMenu ?? throw new Exception($"No DI menu at {at}");
            var popup = TopLevel.GetTopLevel(menu)!;
            var item = menu.Items.OfType<MenuItem>().Single(m => m.Header as string == label);
            var keys = menu.Items.OfType<MenuItem>().ToArray();
            Check(keys.Count(k => k.Classes.Contains("engaged")) == 1 &&
                keys.Zip(keys.Skip(1)).All(pair => pair.First.Bounds.Right <= pair.Second.Bounds.Left &&
                    pair.First.Bounds.Top == pair.Second.Bounds.Top && pair.First.Bounds.Height >= 34),
                "DI selector has one lit key and a single row of separate switches");
            Click(popup, item.TranslatePoint(new Point(50, 13), popup)!.Value);
            Check(!menu.IsOpen, "select " + label + " on the DI pedal");
        }
        var gain = new Point(259, 394);
        Menu(gain, "Learn MIDI CC");
        Check(hardware.Open && !Field<Button>("ApplySettings").IsEnabled, "right-click starts MIDI Learn without opening audio");
        hardware.Inbox.Receive(0x90, 60, 99);
        win.PollMidi();
        Save(Editor(), "midi-learn");
        Send(3, 11, 60);
        Check(!win.OwnedWindows.Any() && win.MidiBindings.Single() == new MidiBinding("Gain", 3, 11) &&
            win.ActiveSettings.Gain == initial.Gain, "learn filters note events, captures channel and CC and leaves the initial value alone");
        Send(2, 11, 127);
        Check(win.ActiveSettings.Gain == initial.Gain, "other MIDI channels ignored");
        Send(3, 11, 127);
        Check(win.ActiveSettings.Gain == 30, "learned CC drives amp gain");
        Menu(gain, "Edit MIDI assignment…", true);
        Field<NumericUpDown>("MidiMin").Value = 15;
        Field<NumericUpDown>("MidiMax").Value = 85;
        Field<CheckBox>("MidiReverse").IsChecked = true;
        Pump();
        Save(Editor(), "midi-edit");
        Confirm();
        Send(3, 11, 127);
        Check(Math.Abs(win.ActiveSettings.Gain - (-12 + 42 * .15)) < 1e-6, "reverse and range adjust the same knob");
        Menu(new(69, 116), "Learn MIDI CC");
        Send(3, 11, 12);
        Check(Field<Button>("ApplySettings").Content as string == "Replace", "a conflicting CC requires explicit replacement");
        Editor().Close(); Pump();
        Check(win.MidiBindings.Single().Target == "Gain", "cancelling a conflict preserves assignments");
        Click(win, new(519,116));
        Menu(new(140, 376), "Assign MIDI CC…");
        Field<ComboBox>("MidiCC").SelectedIndex = 31;
        Confirm();
        Menu(new(611, 457), "Assign MIDI CC…");
        Field<ComboBox>("MidiCC").SelectedIndex = 32;
        Confirm();
        Send(1, 31, 0);
        Send(1, 32, 127);
        Check(win.ActiveSettings.Threshold == -90 && win.ActiveSettings.BdiDrive == 1 &&
            win.ActiveSettings.Dirt == initial.Dirt, "MIDI targets follow the relocated gate and BDI drive knobs");
        Menu(new(140, 376), "Remove MIDI assignment");
        Menu(new(611, 457), "Remove MIDI assignment");
        Menu(new(822, 376), "Assign MIDI CC…");
        Field<ComboBox>("MidiCC").SelectedIndex = 46;
        Confirm();
        Click(win, new(896, 272));
        Menu(new(320, 479), "Edit MIDI assignment…");
        Check(Field<ComboBox>("MidiCC").SelectedIndex == 46, "compressor face and overlay share a MIDI assignment");
        Editor().Close(); Pump();
        Menu(new(600, 479), "Learn MIDI CC");
        Send(1, 15, 25);
        Send(1, 15, 127);
        Check(win.ActiveSettings.Attack == 200, "advanced compressor knob follows its logarithmic range");
        Menu(new(600, 479), "Edit MIDI assignment…");
        Field<CheckBox>("MidiPickup").IsChecked = true;
        Confirm();
        Send(1, 15, 127);
        Click(win, new(940, 278));
        Click(win, new(843,116));
        Menu(new(339, 538), "Learn MIDI CC");
        Send(4, 1, 11);
        Send(4, 1, 127);
        Check(win.ActiveSettings.Eq.Band2.Hz == 20000 && !win.ActiveSettings.Eq.Enabled,
            "post EQ MIDI controls preserve bypass");
        Send(1, 15, 0);
        Check(win.ActiveSettings.Attack == .1, "learning another knob preserves pickup on an active control");
        Menu(new(1140, 560), "Learn MIDI CC");
        Send(4, 2, 50);
        Send(4, 2, 0);
        Check(win.ActiveSettings.Eq.Trim == -24, "post trim is assignable");
        win.Close(); Pump();
        Check(!hardware.Open && files.Read().MidiBindings.Length == 5, "MIDI assignments persist in settings and the port closes");
        win = Open();
        Send(1, 46, 0);
        Check(win.ActiveSettings.KneeCenter == -60, "restored assignment works on a hidden knob");
        Click(win, new(1105, 37));
        Field<ComboBox>("Instrument").SelectedIndex = 1;
        Confirm();
        int started = opens;
        Send(3, 11, 0);
        audio.Process(new float[128]);
        Check(audio.Running && opens == started && Math.Abs(win.ActiveSettings.Gain - (-12 + 42 * .85)) < 1e-6,
            "MIDI adjusts a live knob without reopening the audio stream");
        Click(win, new(519, 116));
        var selector = new Point(481, 267);
        var bdi = win.ActiveSettings;
        Choose(selector, "Meowglass Bsebby");
        Check(win.ActiveSettings == (bdi with { Di = DiModel.MeowglassBsebby }), "swapping DI models preserves bypass and the rest of the rig");
        Click(win, new(481, 594));
        Check(win.ActiveSettings.Bdi, "metal footswitch engages Meowglass");
        Choose(new(409, 339), "Boost");
        Choose(new(553, 339), "Cut");
        Choose(new(432, 497), "250 Hz");
        Choose(new(530, 497), "3 kHz");
        Check(win.ActiveSettings.Bsebby is { Attack: Voicing.Cut, Grunt: Voicing.Boost, LowMidHz: 250, HighMidHz: 3000 },
            "all four switches use the independent schematic settings");
        foreach (var k in PedalLayout.For(win.ActiveSettings.Di).Di.Knobs)
        {
            double before = k.Get(win.ActiveSettings);
            win.MouseWheel(new(k.X, k.Y), new Vector(0, 1), RawInputModifiers.None);
            Pump();
            Check(k.Get(win.ActiveSettings) > before, "Meowglass " + k.Label + " knob");
        }
        Menu(new(625, 330), "Learn MIDI CC");
        Send(2, 18, 23);
        Send(2, 18, 93);
        Check(win.ActiveSettings.Bsebby.Drive == 93.0 / 127 && win.ActiveSettings.BdiDrive == bdi.BdiDrive,
            "Meowglass Drive learns MIDI independently of the BDI");
        Menu(new(625, 330), "Remove MIDI assignment");
        var bassDriver = win.ActiveSettings;
        Click(win, new(195, 780));
        Choose(selector, "BDI-21");
        audio.Process(new float[1024]);
        Check(win.ActiveSettings == (bassDriver with { Di = DiModel.Bdi21 }) && audio.Running && opens == started,
            "swapping back retains both pedal settings without reopening the audio stream");
        win.KeyPressQwerty(PhysicalKey.Digit1, RawInputModifiers.None);
        win.KeyReleaseQwerty(PhysicalKey.Digit1, RawInputModifiers.None);
        Pump();
        Check(win.ActiveSettings == bassDriver, "live patch recall restores the pedal model and switch positions");
        Click(win, new(681, 116));
        Menu(gain, "Remove MIDI assignment");
        var old = win.ActiveSettings.Gain;
        Send(3, 11, 10);
        Check(win.ActiveSettings.Gain == old && win.MidiBindings.Count == 4, "removing a MIDI mapping leaves other mappings in place");
        win.Close(); Pump();
        win = Open(false);
        var savedPedal = bassDriver.Bsebby with { Drive = Math.Round(93.0 / 127, 5), Blend = .565 };
        Check(win.ActiveSettings.Di == DiModel.MeowglassBsebby && win.ActiveSettings.Bsebby == savedPedal &&
            files.Read().Patches[0]?.Sound == win.ActiveSettings, "session and live patch JSON retain the Meowglass pedal");
        Menu(gain, "Learn MIDI CC");
        var manual = Field<Button>("MidiLearn");
        Click(Editor(), manual.TranslatePoint(new Point(10, 10), Editor())!.Value);
        Field<ComboBox>("MidiCC").SelectedIndex = 46;
        Confirm();
        Check(!hardware.Open && win.MidiBindings.Count == 4 &&
            win.MidiBindings.Single(b => b.Channel == 1 && b.CC == 46).Target == "Gain",
            "manual CC replacement works when a saved MIDI input is offline");
        win.Close(); Pump();
    }
}
