namespace Freddie.Dsp;

// BDI21 signal path to X2. VCOM is AC ground. Both branches run
// at the internal rate with finite swing at each active output.
internal sealed class Bdi21
{
    readonly RcNetwork contour, filterA, filterB, outputFilter, outputCoupling;
    readonly double dryZ, wetZ, presenceStop, driveStop, inputRatio, levelGain;
    readonly FeedbackAmp presenceAmp, driveAmp;
    OnePole input, levelFeedback, output;
    OpAmp cleanAmp, a, b, wetBuffer, levelBuffer, booster, toneAmp, outAmp;
    readonly PedalTone eq;
    Ramp drive, presence, blend, level;
    double dryCap, wetCap;
    double lastMix = double.NaN, gd, gw;

    public Bdi21(int fs, AnalogProfile profile)
    {
        var p = new Parts(profile.ToleranceSeed, 2);
        double rail = .5 * profile.BdiSupply;
        var tl = Device.Tl07(rail);
        var rc = Device.Rc4558(rail);
        cleanAmp = new(fs, rc);
        wetBuffer = new(fs, rc);
        a = new(fs, tl);
        b = new(fs, tl);
        levelBuffer = new(fs, tl);
        levelGain = p.R(30, 22e3) / p.R(402, 10e3);
        booster = new(fs, tl, 1 + levelGain);
        toneAmp = new(fs, tl, 2);
        outAmp = new(fs, tl);
        double load = p.R(2, 1e6), total = load + p.R(10, 10e3);
        inputRatio = load / total;
        input = new(fs, p.C(4, 22e-9) * total);
        contour = new(fs, 4, 4,
            new(-1, 1, p.R(16, 100e3)), new(-1, 2, Farads: p.C(19, 22e-9)), new(2, 0, p.R(3, 2200)),
            new(2, 3, Farads: p.C(18, 22e-9)), new(3, 0, p.R(11, 22e3)), new(1, 3, Farads: p.C(17, 22e-9)),
            new(1, 4, Farads: p.C(26, 22e-9)), new(4, 0, p.R(22, 100e3))); // IC3C pin 10
        presenceStop = p.R(24, 3300);
        driveStop = p.R(23, 3300);
        presenceAmp = new(fs, tl, p.R(26, 330e3), p.C(32, 220e-12), p.C(31, 10e-9));
        driveAmp = new(fs, tl, p.R(25, 330e3), p.C(28, 220e-12));

        // IC3A and IC3B unity-gain active filters. C14 and C33 return
        // from buffered outputs rather than loading the positive inputs.
        filterA = new(fs, 4, 3,
            new(-1, 1, p.R(17, 10e3)), new(1, 0, p.R(121, 22e3)), new(1, 2, p.R(122, 22e3)), new(2, 3, p.R(123, 22e3)),
            new(2, 4, p.R(18, 10e3)), new(4, 0, Farads: p.C(23, 47e-9)), new(3, 0, Farads: p.C(13, 470e-12)),
            new(2, 3, Farads: p.C(14, 10e-9), Follower: true));
        filterB = new(fs, 2, 2,
            new(-1, 1, p.R(35, 33e3)), new(1, 2, p.R(34, 33e3)), new(2, 0, Farads: p.C(34, 1.2e-9)),
            new(1, 2, Farads: p.C(33, 2.2e-9), Follower: true));
        outputFilter = new(fs, 2, 1,
            new(-1, 1, p.R(36, 22e3)), new(-1, 2, Farads: p.C(27, 22e-9)), new(1, 2, Farads: p.C(30, 47e-9)),
            new(2, 0, p.R(9, 6200))); // IC1B
        dryZ = 1 / (2.0 * fs * p.C(1, 2.2e-6));
        wetZ = 1 / (2.0 * fs * p.C(12, 47e-9));
        levelFeedback = new(fs, p.R(30, 22e3) * p.C(22, 33e-12));
        eq = new(fs, p.C(29, 33e-12), p, true);
        // T1 is on while the pedal is engaged. Model its small-signal
        // resistance and both bias returns separately. Assume a high-Z load.
        outputCoupling = new(fs, 4, 4,
            new(-1, 1, p.R(33, 1000)), new(1, 2, Farads: p.C(7, 2.2e-6)),
            new(2, 0, p.R(272, 1e6)), new(2, 3, p.Device(1, 60, .30)),
            new(3, 0, p.R(273, 1e6)), new(3, 4, Farads: p.C(10, 2.2e-6)),
            new(4, 0, p.R(29, 10e3)));
        output = new(fs, p.C(9, 47e-6) * p.R(1, 100e3));
    }

    public void Configure(Settings s, int samples)
    {
        drive.Set(driveStop + 100e3 * (1 - s.BdiDrive), samples);
        presence.Set(presenceStop + 100e3 * (1 - s.BdiPresence), samples);
        blend.Set(s.BdiBlend, samples);
        level.Set(s.BdiLevel, samples);
        eq.Configure(s.BdiBass, s.BdiTreble, samples);
    }

    public void Flush()
    {
        input.Flush(); presenceAmp.Flush(); driveAmp.Flush();
        cleanAmp.Flush(); a.Flush(); b.Flush(); wetBuffer.Flush();
        levelBuffer.Flush(); booster.Flush(); toneAmp.Flush(); outAmp.Flush();
        outputCoupling.Flush(); levelFeedback.Flush(); output.Flush();
        contour.Flush(); filterA.Flush(); filterB.Flush(); outputFilter.Flush();
        Level.Flush(ref dryCap); Level.Flush(ref wetCap);
        eq.Flush();
    }

    public void Clear()
    {
        input.Clear(); presenceAmp.Clear(); driveAmp.Clear();
        cleanAmp.Clear(); a.Clear(); b.Clear(); wetBuffer.Clear();
        levelBuffer.Clear(); booster.Clear(); toneAmp.Clear(); outAmp.Clear();
        outputCoupling.Clear();
        levelFeedback.Clear(); output.Clear();
        contour.Clear(); filterA.Clear(); filterB.Clear(); outputFilter.Clear();
        dryCap = wetCap = 0;
        eq.Clear();
    }

    public double Tick(double x)
    {
        double clean = Input(x);
        return Output(clean, Filter(Gain(clean)));
    }

    public void Process(Span<double> samples, Span<double> clean)
    {
        for (int i = 0; i < samples.Length; i++)
        {
            clean[i] = Input(samples[i]);
            samples[i] = Gain(clean[i]);
        }
        foreach (ref double v in samples) v = Filter(v);
        for (int i = 0; i < samples.Length; i++) samples[i] = Output(clean[i], samples[i]);
    }

    // IC1A feeds both ends of the blend circuit, even at full dry.
    double Input(double x) => cleanAmp.Tick((x - input.Low(x)) * inputRatio);

    double Output(double clean, double wet)
    {
        // VR6 wiper loaded by VR4. Include both coupling capacitors so
        // the wet high-pass changes with blend, as on the pedal.
        double mix = blend.Tick();
        if (lastMix != mix)
        {
            lastMix = mix;
            gd = 1 / (dryZ + 100e3 * mix);
            gw = 1 / (wetZ + 100e3 * (1 - mix));
        }
        double v = (gd * (clean - dryCap) + gw * (wet - wetCap)) / (gd + gw + 1 / 100e3);
        dryCap += 2 * dryZ * gd * (clean - v - dryCap);
        wetCap += 2 * wetZ * gw * (wet - v - wetCap);
        double buffered = levelBuffer.Tick(v * level.Tick()); // IC4A
        double boosted = booster.Tick(-levelGain * levelFeedback.Low(buffered)); // IC4B
        double y = toneAmp.Tick(eq.Tick(boosted)); // IC4C
        y = outAmp.Tick(outputCoupling.Tick(y)); // IC4D
        return y - output.Low(y);
    }

    double Gain(double x)
    {
        double v = contour.Tick(x);
        v = presenceAmp.Tick(v, presence.Tick()); // IC3C, VR5
        return driveAmp.Tick(v, drive.Tick()); // IC3D, VR1
    }

    double Filter(double v)
    {
        v = a.Tick(filterA.Tick(v)); // IC3A
        v = b.Tick(filterB.Tick(v)); // IC3B
        return wetBuffer.Tick(outputFilter.Tick(v)); // IC1B
    }
}
