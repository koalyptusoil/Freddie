using Freddie.Dsp;

static class TunerTests
{
    public static void Run(Action<bool, string> check)
    {
        check(new Pitch(41, -10).InTune && new Pitch(42, 10).InTune &&
            !new Pitch(41, -10.01).InTune && !new Pitch(42, 10.01).InTune && !default(Pitch).InTune,
            "in tune includes both 10-cent limits and excludes missing pitches");
        VerifySingleNotes(check);
        VerifyWideTracking(check);
        VerifyLevels(check);
        var six = BassTuning.Tunings[2];
        double[] detune = [-21, 14, 0, -8, 25, -13];
        foreach (int rate in new[] { 44100, 48000, 96000, 192000 })
        {
            var tuner = new PolyphonicTuner(rate);
            var readings = new Pitch[6];
            var audio = Strum(rate, six, detune, 442);
            for (int i = 0; i < audio.Length; i += 137)
                tuner.Push(audio.AsSpan(i, Math.Min(137, audio.Length - i)));
            tuner.Measure(six, 442, readings);
            var errors = readings.Zip(detune, (r, c) => Math.Abs(r.Cents - c));
            Console.WriteLine(string.Join("  ", readings.Select(p => $"{p.Cents:+0.00;-0.00;0}")));
            check(readings.All(r => r.Detected) && errors.Max() < 2, $"six simultaneous detuned strings at {rate} Hz, A=442, max error {errors.Max():0.00} cents");
            var held = readings.ToArray();
            var window = new float[rate / 10];
            tuner.Push(window.AsSpan(0, window.Length - 1));
            tuner.Measure(six, 442, readings);
            check(held.SequenceEqual(readings), $"partial 100 ms windows cannot move the tuner at {rate} Hz");
            tuner.Push(window.AsSpan(window.Length - 1));
            tuner.Measure(six, 442, readings);
            check(!held.SequenceEqual(readings) && readings.All(r => r.Detected),
                $"the next measurement starts exactly at 100 ms at {rate} Hz");
            tuner.Push(new float[rate]);
            tuner.Measure(six, 442, readings);
            check(readings.All(p => !p.Detected), "silence clears readings");
        }

        const int fs = 48000;
        var t = new PolyphonicTuner(fs);
        Pitch[] output = new Pitch[6];
        var four = BassTuning.Tunings[0];
        t.Push(Strum(fs, four, [0, double.NaN, 7, double.NaN]));
        t.Measure(four, 440, output);
        check(output[0].InTune && !output[1].Detected && Math.Abs(output[2].Cents - 7) < 1 && !output[3].Detected, "two-note chord leaves silent strings blank");
        var weak = Strum(fs, four, [-16, double.NaN, 4, double.NaN], firstPartial: 2);
        t.Push(weak);
        t.Measure(four, 440, output);
        check(Math.Abs(output[0].Cents + 16) < 1 && Math.Abs(output[2].Cents - 4) < 1, "recover two missing fundamentals from overtones");
        var drop = BassTuning.Tunings[3];
        t.Push(Strum(fs, drop, [-10, double.NaN, double.NaN, double.NaN]));
        t.Measure(drop, 440, output);
        check(Math.Abs(output[0].Cents + 10) < 1 && output.Skip(1).All(p => !p.Detected), "Drop D octave harmonic is not a second string");
        var wide = new BassTuning("Custom", 12, 25, 37, 55);
        foreach (int index in new[] { 0, 3 })
        {
            double[] offsets = [double.NaN, double.NaN, double.NaN, double.NaN];
            offsets[index] = 10;
            t.Push(Strum(fs, wide, offsets));
            t.Measure(wide, 440, output);
            check(output[index].Detected && Math.Abs(output[index].Cents - 10) < 2,
                $"custom tuning detects {BassTuning.NoteName(wide.Notes[index])} at the range limit");
        }
        var rnd = new Random(5);
        var noise = Enumerable.Range(0, fs).Select(_ => (float)(rnd.NextDouble() - .5) * .08f).ToArray();
        t.Push(noise);
        t.Measure(six, 440, output);
        check(output.All(p => !p.Detected), "broadband noise rejected");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) t.Push(noise.AsSpan(0, 128));
        check(GC.GetAllocatedBytesForCurrentThread() == before, "tuner capture allocates nothing on audio thread");
    }

    static void VerifySingleNotes(Action<bool, string> check)
    {
        const int fs = 44100;
        var tuner = new PolyphonicTuner(fs);
        var pitches = new Pitch[6];
        // Include low open strings, every pitch class, and fretted notes above G3.
        foreach (int note in new[] { 12, 21, 23, 28, 48, 55, 69, 72 }.Concat(Enumerable.Range(29, 12)))
        {
            double cents = (note % 2 == 0 ? 1 : -1) * 23;
            var input = Strum(fs, new BassTuning("single", note), [cents], 442);
            tuner.Push(input);
            tuner.Measure(BassTuning.Chromatic, 442, pitches);
            check(pitches[0].Detected && BassTuning.NearestNote(pitches[0].Hertz, 442) == note &&
                Math.Abs(pitches[0].Cents - cents) < 1.5 && pitches.Skip(1).All(p => !p.Detected),
                $"chromatic {BassTuning.NoteName(note)} at A442, measured {pitches[0].Cents:0.00} cents");
        }
        var last = pitches[0];
        var blank = new float[fs / 10];
        tuner.Push(blank.AsSpan(1));
        tuner.Measure(BassTuning.Chromatic, 442, pitches);
        check(pitches[0] == last, "chromatic holds the last complete 100 ms measurement");
        tuner.Push(blank.AsSpan(0, 1));
        tuner.Push(new float[fs]);
        tuner.Measure(BassTuning.Chromatic, 440, pitches);
        check(!pitches[0].Detected, "chromatic silence clears the note");

        var drop = BassTuning.Tunings[3];
        var missing = Strum(fs, new BassTuning("D1", 26), [14], firstPartial: 2);
        tuner.Push(missing);
        foreach (var mode in new[] { BassTuning.Chromatic, drop })
        {
            tuner.Measure(mode, 440, pitches);
            check(Math.Abs(pitches[0].Cents - 14) < 1 && pitches[0].Hertz is > 36 and < 38 &&
                pitches.Skip(1).All(p => !p.Detected), $"{mode.Name} recognizes low D from its harmonics without lighting D2");
        }

        var six = BassTuning.Tunings[2];
        for (int i = 0; i < six.Notes.Length; i++)
        {
            // No silence between plucks. Old notes are still in the long spectrum.
            var pluck = Strum(fs, new BassTuning("single", six.Notes[i]), [7]);
            tuner.Push(pluck.AsSpan(0, fs * 3 / 10));
            tuner.Measure(six, 440, pitches);
            check(pitches.Count(p => p.Detected) == 1 && pitches[i].InTune,
                $"only the plucked {BassTuning.NoteName(six.Notes[i])} row responds");
        }
        var weak = new float[fs];
        for (int i = 0; i < fs; i++)
        {
            double phase = 2 * Math.PI * BassTuning.Hz(26) * i / fs;
            weak[i] = (float)(.004 * Math.Sin(phase) + .08 * Math.Sin(2 * phase));
        }
        tuner.Push(weak);
        tuner.Measure(drop, 440, pitches);
        check(pitches[0].InTune && !pitches[2].Detected, "a loud octave with a weak low D lights only the bottom row");

        var fifth = new BassTuning("Fifth", 28, 33, 40, 43);
        tuner.Push(Strum(fs, fifth, [double.NaN, 0, 0, double.NaN]));
        tuner.Measure(fifth, 440, pitches);
        check(pitches[1].InTune && pitches[2].InTune, "open A and E a fifth apart remain two separate strings");
        tuner.Push(new float[fs * 3 / 10]);
        tuner.Measure(fifth, 440, pitches);
        check(pitches.All(p => !p.Detected), "old strings do not return after three silent windows");

        var close = new BassTuning("Adjacent", 28, 29, 33, 38);
        tuner.Push(Strum(fs, new BassTuning("E", 28), [44]));
        tuner.Measure(close, 440, pitches);
        check(pitches[0].Detected && pitches.Skip(1).All(p => !p.Detected),
            "one string in two overlapping search bands selects the nearest target");
    }

    static void VerifyWideTracking(Action<bool, string> check)
    {
        const int fs = 48000;
        var tuner = new PolyphonicTuner(fs);
        var pitches = new Pitch[6];
        var six = BassTuning.Tunings[2];
        foreach (double cents in new[] { -225, 200, 235 })
        {
            for (int index = 0; index < six.Notes.Length; index++)
            {
                int note = six.Notes[index];
                tuner.Push(Strum(fs, new BassTuning("single", note), [cents]));
                tuner.Measure(six, 440, pitches);
                check(pitches.Count(p => p.Detected) == 1 && Math.Abs(pitches[index].Cents - cents) < 1,
                    $"wide tracking {BassTuning.NoteName(note)} {cents} cents, measured {pitches[index].Cents:0.0}");
            }
        }
        var four = BassTuning.Tunings[0];
        tuner.Push(Strum(fs, four, [200, double.NaN, 0, double.NaN]));
        tuner.Measure(four, 440, pitches);
        check(Math.Abs(pitches[0].Cents - 200) < 1 && pitches[2].InTune && pitches.Count(p => p.Detected) == 2,
            "a detuned low E and open D remain separate in a strum");
        for (int i = 0; i < six.Notes.Length - 1; i++)
        {
            double[] offsets = Enumerable.Repeat(double.NaN, 6).ToArray();
            offsets[i] = offsets[i + 1] = 0;
            tuner.Push(Strum(fs, six, offsets));
            tuner.Measure(six, 440, pitches);
            check(pitches[i].InTune && pitches[i + 1].InTune && pitches.Count(p => p.Detected) == 2,
                $"adjacent strings {i} and {i + 1} are a chord, not a missing fundamental");
        }

        // Synthetic pickup cancellations. Suppress different low partials,
        // add mild string stiffness, and let higher partials decay faster.
        double[][] spectra =
        [
            [.015, 1, 0, .35, 0, .12],
            [0, 1, 0, .4, .5, .15],
            [0, 0, .7, 1, .44, .22],
            [.12, .08, .2, 0, .5, .45, 1, .2, .3]
        ];
        foreach (var levels in spectra)
        {
            double hz = BassTuning.Hz(30);
            var input = new float[fs];
            for (int i = 0; i < input.Length; i++)
            {
                double t = i / (double)fs;
                double sample = .12 * Math.Sin(2 * Math.PI * 60 * t);
                for (int h = 1; h <= levels.Length; h++)
                {
                    double partial = hz * h * Math.Sqrt(1 + .00006 * (h * h - 1));
                    sample += levels[h - 1] * Math.Exp(-t * (.6 + .1 * h)) * Math.Sin(2 * Math.PI * partial * t + h);
                }
                input[i] = (float)(.08 * sample);
            }
            tuner.Push(input);
            foreach (var mode in new[] { BassTuning.Chromatic, four })
            {
                tuner.Measure(mode, 440, pitches);
                check(pitches.Count(p => p.Detected) == 1 && Math.Abs(pitches[0].Hertz - hz) < .08,
                    $"{mode.Name} follows the root under a dominant partial {Array.IndexOf(levels, 1.0) + 1}, measured {pitches[0].Hertz:0.00} Hz");
            }
        }
    }

    static void VerifyLevels(Action<bool, string> check)
    {
        const int rate = 48000;
        var tuner = new PolyphonicTuner(rate);
        Pitch[] pitches = new Pitch[6];
        var four = BassTuning.Tunings[0];
        void Feed(int windows, params (int Midi, double Level)[] tones)
        {
            var input = new float[windows * rate / 10];
            foreach (var (midi, level) in tones)
            {
                double step = Math.Tau * BassTuning.Hz(midi) / rate;
                for (int i = 0; i < input.Length; i++) input[i] += (float)(level * Math.Sin(i * step));
            }
            tuner.Push(input);
            tuner.Measure(BassTuning.Chromatic, 440, pitches);
        }

        Feed(3, (28, .00016));
        check(!pitches[0].Detected, "a faint tone alone cannot open the tuner");
        Feed(3, (28, .0004));
        check(pitches[0].InTune, "a deliberate quiet pluck opens the tuner");
        Feed(3, (28, .00016));
        check(pitches[0].InTune, "a held note can fade below the opening threshold");
        Feed(3, (28, .05), (40, .035));
        Feed(3, (28, .032), (40, .026), (38, .048));
        check(pitches[0].Hertz is > 41 and < 42, "a slightly louder competing peak does not steal an established E");
        var held = pitches[0];
        for (int i = 0; i < 10; i++) tuner.Measure(BassTuning.Chromatic, 440, pitches);
        check(held == pitches[0], "polling twice cannot advance the note or its level envelope");
        Feed(3, (28, .012), (40, .009), (38, .05));
        check(pitches[0].Hertz is > 73 and < 74, "a clear new pluck takes over from a ringing note");
        Feed(3, (33, .001));
        check(!pitches[0].Detected, "faint sympathetic ringing cannot replace a much stronger pluck");
        tuner.ResetCapture();
        Feed(3, (33, .001));
        check(pitches[0].InTune, "new capture clears the old level threshold");
        Feed(3, (28, .05), (40, .04));
        Feed(3, (40, .027));
        check(pitches[0].Hertz is > 41 and < 42, "an octave that outlasts the root keeps the original pitch");
        Feed(3, (40, .065));
        check(pitches[0].Hertz is > 82 and < 83, "a fresh octave attack changes the reading");
        Feed(8, (28, .05), (38, .032), (33, .004));
        tuner.Measure(four, 440, pitches);
        check(pitches[0].InTune && pitches[2].InTune && pitches.Count(p => p.Detected) == 2,
            "a quiet ringing third string stays dark beneath a two-note chord");
    }

    static float[] Strum(int fs, BassTuning tuning, double[] offsets, double concertA = 440, int firstPartial = 1)
    {
        var x = new float[fs];
        var rng = new Random(17);
        for (int i = 0; i < x.Length; i++) x[i] = (float)((rng.NextDouble() - .5) * .002);
        for (int j = 0; j < tuning.Notes.Length; j++)
        {
            if (double.IsNaN(offsets[j])) continue;
            double hz = concertA * Math.Pow(2, (tuning.Notes[j] - 69 + offsets[j] / 100) / 12.0);
            for (int h = firstPartial; h <= 6; h++)
            {
                double phase = 2 * Math.PI * rng.NextDouble();
                for (int i = j * fs / 60; i < x.Length; i++)
                {
                    double t = (double)i / fs - j / 60.0;
                    x[i] += (float)(.065 / h * Math.Sin(2 * Math.PI * hz * h * t + phase) * Math.Exp(-t * (.8 + .1 * h)));
                }
            }
        }
        return x;
    }
}
