using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Freddie.App;
using Freddie.Dsp;
using static DesktopInput;
using static TestAssert;

sealed class TuningTests(DesktopRig rig, TestArtifacts output)
{
    readonly AmpWindow win = rig.Window;
    readonly MockAudio audio = rig.Audio;

    readonly TunerDemo strum = new(rig.Audio.Rate);
    TuningNotes previous;
    int position;

    float[] PlayStrings()
    {
        var tuning = TuningNotes.From(win.Targets);
        if (tuning != previous) position = 0;
        previous = tuning;
        var block = new float[4096];
        strum.Fill(tuning, ref position, block);
        audio.Process(block);
        return block;
    }

    public void VerifyStrings()
    {
        Click(win, TunerTab);
        Check(win.Targets == BassTuning.Chromatic, "tuner starts in chromatic single-string mode");
        var muted = PlayStrings();
        Check(muted.Skip(250).All(v => v == 0), "tuner fades monitor to silence");
        for (int i = 0; i < 10; i++) PlayStrings();
        WaitForMeter();
        Pump();

        Check(win.TunerReadings[0].Hertz is > 40 and < 42 && win.TunerReadings.ToArray().Count(n => n.Detected) == 1,
            "chromatic displays a single bass note on the muted input");
        TestArtifacts.Capture(win, output.Chromatic);
        Click(win, new(440, 238));
        Check(SelectBox(win, "StringCount").SelectedIndex == 0, "creating a tuning from chromatic starts with four strings");
        win.OwnedWindows.Single().Close();
        Pump();
        ChooseTuning(win, "4 · Standard");
        for (int i = 0; i < 10; i++) PlayStrings();
        WaitForMeter();
        Check(win.TunerReadings.ToArray().Count(p => p.Detected) == 4, "muted strum reports four notes");
        TestArtifacts.Capture(win, output.Tuner);
        Check(win.FocusString == 0, "large note follows most detuned active string");
        Click(win, new(995, 455));
        Check(win.FocusString == 2, "pin D on LED display");
        Click(win, new(995, 455));
        Check(win.FocusString == 0, "release pin and resume automatic focus");
        Click(win, new(600, 352));
        Check(win.FocusString == 3, "clicking the top LED row pins the high G string");
        Click(win, new(600, 352));
        Check(win.FocusString == 0, "second row click restores automatic focus");
        ChooseTuning(win, "5 · Standard");
        for (int i = 0; i < 10; i++) PlayStrings();
        WaitForMeter(); Pump();
        Check(win.TunerReadings.ToArray().Count(p => p.Detected) == 5, "change to five strings");
        TestArtifacts.Capture(win, output.FiveString);
        ChooseTuning(win, "6 · Standard");
        for (int i = 0; i < 10; i++) PlayStrings();
        WaitForMeter(); Pump();
        Check(win.TunerReadings.ToArray().Count(p => p.Detected) == 6, "change to six strings");
        TestArtifacts.Capture(win, output.SixString);
        EditCustomTuning();
        ChooseTuning(win, "6 · Standard");
        for (int i = 0; i < 10; i++) PlayStrings();
        WaitForMeter();
        Click(win, new(697, 238));
        PlayStrings();
        WaitForMeter(); Pump();
        Check(win.TunerReadings[0].Cents < -17, "calibration moves the readings");
        Click(win, new(940, 238));
        Check(PlayStrings().Any(v => Math.Abs(v) > .001), "monitor while tuning");
        Click(win, new(940, 238));
        PlayStrings();
        Click(win, StompTab);
        Check(PlayStrings().Any(v => Math.Abs(v) > .001), "closing tuner restores output");
    }

    void EditCustomTuning()
    {
        int beforeTuning = rig.Opens;
        Click(win, new(440, 238));
        var editor = win.OwnedWindows.Single();
        var saveTuning = editor.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ApplySettings");
        Check(!saveTuning.IsEnabled, "custom tuning requires a name");
        TuningName(win).Text = "C Standard";
        SelectBox(win, "StringCount").SelectedIndex = 0;
        Pump();
        SelectBox(win, "Pitch1").SelectedIndex = 33 - BassTuning.Lowest;
        Check(!saveTuning.IsEnabled, "duplicate open pitches cannot be saved");
        int[] cStandard = [24, 29, 34, 39];
        for (int i = 0; i < 4; i++) SelectBox(win, $"Pitch{i+1}").SelectedIndex = cStandard[i] - BassTuning.Lowest;
        Pump();
        if (output.TuningEditor != null) { WaitForMeter(); editor.CaptureRenderedFrame()!.Save(output.TuningEditor); }
        Confirm(win);
        Check(win.Targets.Name == "C Standard" && win.Targets.Notes.SequenceEqual(cStandard) && win.FocusString == 0, "save and select a new four-string tuning");
        for (int i = 0; i < 10; i++) PlayStrings();
        WaitForMeter();
        Check(win.TunerReadings[0].Hertz is > 32 and < 33 && win.TunerReadings.ToArray().Count(n => n.Detected) == 4 && rig.Opens == beforeTuning, "custom strum follows the new targets without reopening audio");
        TestArtifacts.Capture(win, output.CustomTuning);
        ChooseTuning(win, "Edit current tuning…", output.TuningMenu);
        TuningName(win).Text = "Drop C";
        SelectBox(win, "Pitch2").SelectedIndex = 31 - BassTuning.Lowest;
        SelectBox(win, "Pitch3").SelectedIndex = 36 - BassTuning.Lowest;
        SelectBox(win, "Pitch4").SelectedIndex = 41 - BassTuning.Lowest;
        Confirm(win);
        Check(win.Targets.Name == "Drop C" && win.Targets.Notes[1] == 31, "rename and edit a custom tuning");
        ChooseTuning(win, "New tuning…");
        TuningName(win).Text = " drop c ";
        Pump();
        Check(!win.OwnedWindows.Single().GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ApplySettings").IsEnabled, "duplicate tuning names rejected");
        win.OwnedWindows.Single().Close(); Pump();
    }

    public void VerifyLive()
    {
        Click(win, new(1105, 37));
        StartLive(win);
        if (audio.Input != "bass" || !audio.Running)
            Console.WriteLine($"Input={audio.Input} running={audio.Running}, windows={win.OwnedWindows.Count()}");
        Check(audio.Input == "bass" && audio.Running, "switch to selected live channel");
        Click(win, TunerTab);
        Click(win, new(600, 238));
        audio.FeedQuietChord();
        WaitForMeter();
        Check(win.TunerReadings[1].InTune && win.TunerReadings[3].InTune, "quiet live E and D detected before gate and drive");
        void Pluck(int midi)
        {
            audio.Process(Enumerable.Range(0, audio.Rate / 2).Select(i =>
                (float)(.05 * Math.Sin(2 * Math.PI * BassTuning.Hz(midi) * i / audio.Rate))).ToArray());
            WaitForMeter();
        }
        Pluck(43);
        Check(win.FocusString == 4 && win.TunerReadings[4].InTune && win.TunerReadings.ToArray().Count(n => n.Detected) == 1,
            "a single pluck clears the previous chord and focuses only G");
        Click(win, new(600, 430)); // Pin E1 on the six-string display.
        Pluck(31);
        Check(win.FocusString == 1 && Math.Abs(win.TunerReadings[1].Cents - 300) < 1,
            "a pinned E follows an isolated pluck three semitones sharp");
        Click(win, new(600, 430));
        Pluck(31);
        Check(win.FocusString == 2 && Math.Abs(win.TunerReadings[2].Cents + 200) < 1,
            "unpinning follows the nearest open string two semitones flat");
        ChooseTuning(win, "Chromatic");
        Pluck(30);
        Check(win.TunerReadings[0].InTune && BassTuning.NearestNote(win.TunerReadings[0].Hertz, 440) == 30,
            "chromatic recognizes Gb1 outside the open-string targets");
        // The sustained note has a quieter fundamental than the competing D.
        var mixture = new float[audio.Rate / 3];
        for (int i = 0; i < mixture.Length; i++)
        {
            double t = Math.Tau * i / audio.Rate;
            mixture[i] = (float)(.032 * Math.Sin(t * BassTuning.Hz(30)) + .026 * Math.Sin(t * BassTuning.Hz(42))
                + .048 * Math.Sin(t * BassTuning.Hz(38)));
        }
        audio.Process(mixture);
        for (int i = 0; i < 3; i++) WaitForMeter();
        Check(win.TunerReadings[0].InTune && BassTuning.NearestNote(win.TunerReadings[0].Hertz, 440) == 30,
            "chromatic keeps the established note through a louder competing peak");
        ChooseTuning(win, "Drop C");
        audio.Process(Enumerable.Range(0, audio.Rate).Select(i => (float)(.05 * Math.Sin(2 * Math.PI * BassTuning.Hz(31) * i / audio.Rate))).ToArray());
        WaitForMeter();
        Check(win.TunerReadings[1].InTune && !win.TunerReadings[4].Detected, "custom live targets receive G1 and clear old readings");
    }
}
