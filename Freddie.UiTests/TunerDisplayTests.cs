using Freddie.App;
using Freddie.Dsp;
using SkiaSharp;
using static TestAssert;

static class TunerDisplayTests
{
    public static void Run()
    {
        VerifySmoothing();
        VerifyCaptureChange();
        using var art = new PanelArt();
        using var frame = new SKBitmap(PanelArt.W, PanelArt.H);
        using var canvas = new SKCanvas(frame);
        var single = new TunerView(BassTuning.Chromatic, 440, true, [new(46.25, 0)], 0, false);
        art.Draw(canvas, new Display(new(), "Clean", CabinetLabel.Studio, "bass", "", Live: true, Tuner: single, View: RigView.Tuner));
        Check(frame.GetPixel(600, 391).Green > 180 && frame.GetPixel(600, 365).Green < 50 &&
            frame.GetPixel(600, 417).Green < 50 && frame.GetPixel(626, 540).Red > 180,
            "chromatic uses the middle LED row and lights the flat sign for Gb");
        // Include a missing string, both tolerance boundaries and an off-scale
        // note. The selected note must not suppress the other illuminated rows.
        Pitch[] notes = [new(31, -25), new(41, 10), default, new(73, 10.1), new(98, -10), new(135, 58)];
        int?[] expected = [-3, 0, null, 1, 0, 8];
        foreach (var tuning in BassTuning.Tunings)
        {
            int count = tuning.Notes.Length;
            foreach (int focus in new[] { 0, 2, count - 1 })
            {
                var view = new TunerView(tuning, 440, true, notes, focus, focus != 0);
                art.Draw(canvas, new Display(new(), "Clean", CabinetLabel.Studio, "bass", "", Live: true, Tuner: view, View: RigView.Tuner));
                for (int row = 0; row < count; row++)
                {
                    int index = count - 1 - row;
                    if (PanelArt.StringAt(count, row % 2 == 0 ? 205 : 995, 480 + 25 * (2 * row + 1 - count)) != index)
                        throw new Exception($"Incorrect side readout for {tuning.Name}, row {row}");
                    for (int column = -8; column <= 8; column++)
                    {
                        int x = 600 + column * 19;
                        int y = 391 + 13 * (2 * row + 1 - count) + column * column * 5 / 8;
                        var led = frame.GetPixel(x, y);
                        bool lit = expected[index] == column;
                        if ((led.Red > 180) != (lit && column != 0) || (led.Green > 180) != (lit && column == 0))
                            throw new Exception($"Incorrect LED in {tuning.Name} at row {row}, column {column}, focus {focus}");
                        if (PanelArt.StringAt(count, x, y) != index)
                            throw new Exception($"Incorrect hit target for {tuning.Name}, row {row}");
                    }
                }
            }
        }
        Console.WriteLine("PASS  all tunings keep distinct LED rows for flat, sharp, centered and missing notes regardless of focus");
    }

    static void VerifyCaptureChange()
    {
        var audio = new MockAudio();
        using var session = new AudioSession(audio);
        var controls = new Controls(new Settings(), TuningNotes.From(BassTuning.Tunings[0]), 440, true);
        session.Start(new(false, "bass", []), controls, [1]);
        audio.FeedQuietChord();
        var notes = new Pitch[6];
        session.Poll(notes);
        Check(notes[0].InTune && notes[2].InTune, "quiet strings are audible before changing tuning");
        session.Change(controls with { Tuning = TuningNotes.From(BassTuning.Tunings[2]) });
        session.Poll(notes);
        Check(notes.All(n => !n.Detected), "a new tuning cannot display stale pitches before its first audio block");
        audio.FeedQuietChord();
        session.Poll(notes);
        Check(notes[1].InTune && notes[3].InTune, "a new capture starts with independent pitch and level history");
    }

    static void VerifySmoothing()
    {
        var filter = new PitchSmoother();
        Pitch low = new(41.2, 0), high = new(55, 0);
        Check(filter.Chromatic(low, 440) == low && filter.Chromatic(high, 440) == low &&
            filter.Chromatic(high, 440) == high, "chromatic ignores a one-frame jump and switches without averaging different notes");
        filter = new();
        Pitch steady = new(55, 0), sharp = new(56, 31);
        Check(filter.Update(steady) == steady, "a new string appears immediately");
        Check(filter.Update(sharp) == steady && filter.Update(steady) == steady, "one pitch spike leaves the display steady");
        Pitch wobble = new(55.01, .3);
        Check(filter.Update(wobble) == steady && filter.Update(wobble) == steady, "sub-cent wobble leaves both readouts steady");
        Check(filter.Update(sharp) == steady, "a pitch change must persist across measurements");
        var moving = filter.Update(sharp);
        Check(moving.Cents is > 0 and < 16 && moving.Hertz is > 55 and < 55.6, "sustained changes move both readouts gradually");
        for (int i = 0; i < 3; i++) moving = filter.Update(sharp);
        Check(Math.Abs(moving.Cents - sharp.Cents) < 3, "the readout follows a sustained change within five 100 ms windows");
        Check(filter.Update(default) == moving && filter.Update(default) == moving,
            "brief dropouts hold the last reading");
        Check(!filter.Update(default).Detected && filter.Update(steady) == steady, "silence clears the display and its history");
        filter = new();
        filter.Update(new(55.33, 10.2));
        filter.Update(new(55.32, 10));
        Check(filter.Update(new(55.32, 10)).InTune, "small corrections can still reach the exact tolerance boundary");
    }
}
