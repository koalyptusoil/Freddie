namespace Freddie.Dsp;

// Warbass Microtubes B7K Clone, rev 1.0 (darkglass.png). AC volts around
// the local bias point. All stages run at the DI slot's oversampled rate.
internal sealed class Meowglass
{
    readonly FetPair fets;
    readonly Inverter inverter;
    readonly RcNetwork filter1, filter2;
    readonly PedalTone tone;
    readonly Mid lowMid, highMid;
    readonly FeedbackAmp driveAmp;
    readonly Parts parts;
    readonly double driveStop, outputGain, bufferRatio;
    OnePole input, coupling, midCoupling, buffer, output;
    OpAmp inputAmp, wetAmp, stage1, stage2, blendAmp, toneAmp, loAmp, hiAmp, bufferAmp, outAmp;
    Ramp drive, level, blend;

    public Meowglass(int rate, AnalogProfile? profile = null)
    {
        profile ??= new();
        var p = parts = new Parts(profile.ToleranceSeed, 3);
        double rail = (profile.BsebbySupply - .22) / 2; // D3, estimated Schottky drop
        var tl = Device.Tl07(rail);
        inputAmp = new(rate, tl);
        wetAmp = new(rate, tl);
        stage1 = new(rate, tl);
        stage2 = new(rate, tl);
        blendAmp = new(rate, tl);
        toneAmp = new(rate, tl, 2);
        loAmp = new(rate, tl, 2);
        hiAmp = new(rate, tl, 2);
        bufferAmp = new(rate, tl);
        outputGain = p.R(47, 22e3) / p.R(46, 10e3);
        outAmp = new(rate, tl, 1 + outputGain);
        input = new(rate, p.R(2, 1e6) * p.C(1, 100e-9)); // R2/C1
        fets = new(rate, rail, p);
        driveStop = p.R(16, 3300);
        driveAmp = new(rate, tl, p.R(15, 330e3), p.C(10, 47e-12));
        inverter = new(rate, rail, p);
        double load = p.R(20, 1e6), total = p.R(19, 10e3) + load;
        bufferRatio = load / total;
        coupling = new(rate, total * p.C(15, 2.2e-6));
        // IC4.1 and IC4.2. C18 and C20 see the buffered outputs.
        filter1 = new(rate, 4, 4,
            new(-1, 1, Farads: p.C(16, 680e-12)), new(-1, 2, p.R(21, 100e3)), new(2, 0, Farads: p.C(17, 22e-9)),
            new(2, 1, p.R(22, 33e3)), new(1, 3, p.R(23, 10e3)), new(3, 4, p.R(24, 22e3)),
            new(3, 4, Farads: p.C(18, 1e-9), Follower: true), new(4, 0, Farads: p.C(19, 1e-9)));
        filter2 = new(rate, 2, 2,
            new(-1, 1, p.R(25, 22e3)), new(1, 2, p.R(26, 47e3)), new(1, 2, Farads: p.C(20, 2.2e-9), Follower: true),
            new(2, 0, Farads: p.C(21, 1e-9)));
        tone = new(rate, p.C(27, 47e-12), p, false); // C22-C27, R27-R31
        midCoupling = new(rate, 53.3e3 * p.C(28, 2.2e-6)); // C28, nominal center-position load
        lowMid = new(rate);
        highMid = new(rate);
        buffer = new(rate, 1e6 * p.C(41, 2.2e-6)); // C41, assumed IC6.1 bias return
        output = new(rate, p.R(41, 100e3) * p.C(42, 2.2e-6)); // C42/R41, high impedance load
    }

    public void Configure(in BsebbySettings s, int n)
    {
        fets.Configure(s.Attack, n);
        // C100K wired as a rheostat, A100K level. Approximate 10% audio tapers.
        double resistance = driveStop + 100e3 * Taper(1 - s.Drive);
        drive.Set(resistance, n);
        inverter.Configure(s.Grunt, n);
        level.Set(Taper(s.Level), n);
        blend.Set(s.Blend, n);
        tone.Configure(s.Bass, s.Treble, n);
        // S1/S2 switch both capacitor banks together, per the drawing.
        var p = parts;
        var lo = s.LowMidHz switch { 250 => (p.C(29, 68e-9), p.C(33, 6.8e-9)), 500 => (p.C(30, 22e-9), p.C(32, 2.2e-9)), _ => (0d, 0d) };
        var hi = s.HighMidHz switch { 750 => (p.C(35, 22e-9), p.C(39, 2.2e-9)), 1500 => (p.C(36, 6.8e-9), p.C(38, 680e-12)), _ => (0d, 0d) };
        lowMid.Configure(s.LowMid, lo.Item1 + p.C(31, 22e-9), lo.Item2 + p.C(34, 2.2e-9), n);
        highMid.Configure(s.HighMid, hi.Item1 + p.C(37, 6.8e-9), hi.Item2 + p.C(40, 680e-12), n);
    }

    static double Taper(double t) => (Math.Pow(81, t) - 1) / 80;

    public void Flush()
    {
        input.Flush(); fets.Flush(); driveAmp.Flush(); inverter.Flush();
        inputAmp.Flush(); wetAmp.Flush(); stage1.Flush(); stage2.Flush(); blendAmp.Flush();
        toneAmp.Flush(); loAmp.Flush(); hiAmp.Flush(); bufferAmp.Flush(); outAmp.Flush();
        coupling.Flush(); filter1.Flush(); filter2.Flush(); tone.Flush();
        midCoupling.Flush(); lowMid.Flush(); highMid.Flush(); buffer.Flush(); output.Flush();
    }

    public void Clear()
    {
        input.Clear(); fets.Clear(); driveAmp.Clear(); inverter.Clear();
        inputAmp.Clear(); wetAmp.Clear(); stage1.Clear(); stage2.Clear(); blendAmp.Clear();
        toneAmp.Clear(); loAmp.Clear(); hiAmp.Clear(); bufferAmp.Clear(); outAmp.Clear();
        coupling.Clear(); filter1.Clear(); filter2.Clear(); tone.Clear();
        midCoupling.Clear(); lowMid.Clear(); highMid.Clear(); buffer.Clear(); output.Clear();
    }

    public double Tick(double x)
    {
        double clean = Input(x);
        return Output(Blend(clean, Filter(Clip(fets.Tick(clean)))));
    }

    public void Process(Span<double> samples, Span<double> clean)
    {
        for (int i = 0; i < samples.Length; i++)
        {
            clean[i] = Input(samples[i]);
            samples[i] = fets.Tick(clean[i]);
        }
        foreach (ref double v in samples) v = Clip(v);
        foreach (ref double v in samples) v = Filter(v);
        for (int i = 0; i < samples.Length; i++) samples[i] = Blend(clean[i], samples[i]);
        foreach (ref double v in samples) v = Output(v);
    }

    double Input(double x) => inputAmp.Tick(x - input.Low(x)); // IC1.1

    double Clip(double v)
    {
        v = driveAmp.Tick(v, drive.Tick()); // IC3.1
        return inverter.Tick(v);
    }

    double Filter(double v)
    {
        v = wetAmp.Tick((v - coupling.Low(v)) * bufferRatio); // IC3.2
        return stage2.Tick(filter2.Tick(stage1.Tick(filter1.Tick(v))));
    }

    double Blend(double clean, double wet)
    {
        // The 100k blend track loads the volume wiper. Only the wet
        // branch has a level control. The two paths meet before all EQ.
        double t = level.Tick(), load = t * (1 - t);
        double wiper = (t * wet + load * clean) / (1 + load);
        double v = blendAmp.Tick(clean + blend.Tick() * (wiper - clean)); // IC1.2
        return toneAmp.Tick(tone.Tick(v));
    }

    double Output(double v)
    {
        v = loAmp.Tick(-lowMid.Tick(v - midCoupling.Low(v))); // IC5.1
        v = hiAmp.Tick(-highMid.Tick(v)); // IC6.2
        v = bufferAmp.Tick(v - buffer.Low(v)); // IC6.1
        v = outAmp.Tick(-outputGain * v); // IC7.2, R47/R46
        return v - output.Low(v);
    }

    // Matched MMBFJ201 assumption. The square law with a source resistor
    // reduces to a quadratic in overdrive. Use the cancellation-free root.
    internal sealed class FetPair
    {
        const double Pinch = .8;
        readonly double beta, r6, idle, bias;
        readonly double sourceA, gateRatio;
        readonly Load cut, flat, boost;
        OnePole coupling;
        double source;
        Load selected;

        public FetPair(int rate, double rail, Parts p)
        {
            beta = p.Device(2, .5e-3, .20) / (Pinch * Pinch);
            r6 = p.R(6, 3300);
            idle = Current(Pinch, r6, beta);
            bias = r6 * idle;
            double rg = p.R(5, 1e6), total = p.R(4, 100e3) + rg;
            gateRatio = rg / total;
            coupling = new(rate, total * p.C(2, 1e-9)); // C2, R4/R5
            sourceA = 1 / (1 + 2 * rate * r6 * p.C(3, 220e-9)); // C3
            cut = new(rate, Voicing.Cut, rail, beta, bias, p);
            selected = flat = new(rate, Voicing.Flat, rail, beta, bias, p);
            boost = new(rate, Voicing.Boost, rail, beta, bias, p);
        }

        static double Current(double overdrive, double r, double beta)
        {
            if (overdrive <= 0) return 0;
            double v = 2 * overdrive / (1 + Math.Sqrt(1 + 4 * r * beta * overdrive));
            return beta * v * v;
        }

        public void Configure(Voicing attack, int n)
        {
            var next = attack switch { Voicing.Cut => cut, Voicing.Boost => boost, _ => flat };
            if (n > 0 && next == selected) return;
            cut.Configure(next, selected, n);
            flat.Configure(next, selected, n);
            boost.Configure(next, selected, n);
            selected = next;
        }

        public void Flush()
        {
            coupling.Flush(); Level.Flush(ref source);
            cut.Flush(); flat.Flush(); boost.Flush();
        }

        public void Clear()
        {
            coupling.Clear(); source = 0;
            cut.Clear(); flat.Clear(); boost.Clear();
        }

        public double Tick(double x)
        {
            double gate = (x - coupling.Low(x)) * gateRatio;
            double h = (1 - sourceA) * source;
            double i = Current(Pinch - bias + gate - h + sourceA * bias, sourceA * r6, beta);
            double vs = h + sourceA * r6 * (i - idle);
            source = 2 * vs - source;

            return cut.Tick(i, vs) + flat.Tick(i, vs) + boost.Tick(i, vs);
        }

        sealed class Load
        {
            const double Rout = 100e3; // estimated parallel drain resistance
            readonly RcNetwork rc;
            readonly double boot, z, rail, beta, upperBias, currentOffset, lowerLimit;
            const double GateLoad = 500e3; // R7 || R8
            double state, weight;
            Ramp mix;

            public Load(int rate, Voicing mode, double rail, double beta, double bias, Parts p)
            {
                this.rail = rail;
                this.beta = beta;
                // At DC C9 is open, but R9/R12/R13 draw current through Q1.
                double load = p.R(9, 200e3) + p.R(12, 470e3) + p.R(13, 470e3);
                double idle = bias / p.R(6, 3300);
                upperBias = bias;
                for (int i = 0; i < 6; i++)
                    upperBias = Pinch - Math.Sqrt((idle + (rail + upperBias) / load) / beta);
                currentOffset = (rail + upperBias) / load;
                lowerLimit = bias - rail - upperBias;
                boot = 1 / (1 + 2 * rate * GateLoad * p.C(4, 22e-9)); // C4
                // Norton excitation at the Q1 source/Q2 drain junction.
                var c8 = mode switch
                {
                    Voicing.Cut => new RcNetwork.Part(5, 0, Farads: p.C(8, 220e-12)),
                    Voicing.Boost => new RcNetwork.Part(5, 4, Farads: p.C(8, 220e-12)),
                    _ => new RcNetwork.Part(0, 0, 1)
                };
                rc = new(rate, 6, 6, new(-1, 1, Rout),
                    new(1, 2, Farads: p.C(5, 22e-9)), new(2, 3, Farads: p.C(6, 22e-9)), new(3, 4, Farads: p.C(7, 22e-9)),
                    new(2, 0, p.R(10, 6800)), new(3, 0, p.R(11, 22e3)), new(1, 4, p.R(9, 200e3)), new(4, 5, p.R(12, 470e3)),
                    new(5, 0, p.R(13, 470e3)), new(5, 6, Farads: p.C(9, 100e-9)), new(6, 0, p.R(14, 1e6)), c8);
                z = 1 / (1 / (Rout * rc.PortGain) + (1 - boot) / GateLoad);
            }

            public void Configure(Load next, Load previous, int n)
            {
                if (this == next && weight == 0 && n > 0)
                {
                    // SW1 changes only C8. Carry over C4, C5, C6, C7 and C9
                    // so inactive switch positions can sleep between fades.
                    state = previous.state;
                    rc.CopyCapacitorsFrom(previous.rc, 4);
                }
                mix.Set(this == next ? 1 : 0, n);
            }

            public void Flush() { rc.Flush(); Level.Flush(ref state); }
            public void Clear() { rc.Clear(); state = weight = 0; }

            public double Tick(double drain, double vs)
            {
                weight = mix.Tick();
                if (weight == 0) return 0;
                double h = (1 - boot) * state;
                double history = rc.PortHistory();
                // The bootstrap draws current through its bias divider too.
                double free = history - z * (drain + currentOffset + ((1 - boot) * history - h) / GateLoad);
                double upper = Current(Pinch - upperBias - h - boot * free, boot * z, beta);
                double v = Math.Clamp(free + z * upper, Math.Min(0, vs + lowerLimit), rail - upperBias);
                state = 2 * (h + boot * v) - state;
                return weight * rc.Tick((v - history) / rc.PortGain);
            }
        }
    }

    // TI CD4049UB Fig. 5-7. Model IC2's transition around 42% Vcc,
    // leaving unequal positive and negative swings relative to bias.
    sealed class Inverter(int rate, double rail, Parts p)
    {
        readonly double gc = 2 * rate * p.C(14, 22e-12), gi = 2 * rate * 15e-12;
        readonly double rf = p.R(18, 330e3), rs = p.R(17, 6800);
        readonly double pos = 1.16 * rail, neg = .84 * rail;
        Ramp impedance;
        double series, feedback, input;

        public void Configure(Voicing grunt, int n)
        {
            double cap = p.C(11, 4.7e-9) + (grunt switch { Voicing.Cut => 0, Voicing.Flat => p.C(12, 47e-9), _ => p.C(13, 220e-9) });
            impedance.Set(1 / (2 * rate * cap), n);
        }

        public void Flush()
        {
            Level.Flush(ref series); Level.Flush(ref feedback); Level.Flush(ref input);
        }

        public void Clear() => series = feedback = input = 0;

        public double Tick(double x)
        {
            const double gain = 30; // estimated local slope at the bias point
            double z = impedance.Tick(), gs = 1 / (rs + z), g = gc + 1 / rf;
            double rhs = gs * (x - series) + gc * feedback + gi * input;
            double total = gs + g + gi, a = total / gain;
            double peak = rhs > 0 ? neg : pos, knee = .72 * peak;
            double y = -rhs / (a + g);
            if (Math.Abs(y) > knee)
            {
                // Beyond the knee the inverter adds width*u/(1+u), with
                // u = excess input * gain / width. Solve KCL for u,
                // including R18/C14, before updating the charge histories.
                double width = peak - knee;
                double r = (Math.Abs(rhs) - (a + g) * knee) / width;
                double b = a + g - r, d = Math.Sqrt(b * b + 4 * a * r);
                double u = b >= 0 ? 2 * r / (d + b) : (d - b) / (2 * a);
                y = Math.CopySign(knee + width * u / (1 + u), y);
            }
            double v = Math.Clamp((rhs + g * y) / total, -neg - .6, pos + .6);
            series += 2 * z * gs * (x - series - v);
            feedback = 2 * (v - y) - feedback;
            input = 2 * v - input;
            return y;
        }
    }

    // IC5.1 / IC6.2. Eliminate the two pot ends and wiper at the
    // summing node. The resulting biquad has the same constant and s²
    // terms in numerator and denominator. At noon they cancel exactly.
    sealed class Mid(int rate)
    {
        Ramp a1, a2, a3, band;
        double s1, s2;

        public void Configure(double position, double bridgeC, double wiperC, int n)
        {
            const double r = 2200, pot = 100e3, rb = 220e3, a = 1 + 2 * r / pot;
            double k = 2 * position - 1, b = 2 * r * bridgeC;
            double t = wiperC * ((rb + r) / 2 + position * (1 - position) * pot);
            double d1 = a * t + b - wiperC * k * (rb - r * k) / 2;
            double norm = Math.Sqrt(a * b * t);
            double g = a / (2 * rate * norm);
            double v = 1 / (1 + g * (g + d1 / norm));
            a1.Set(v, n); a2.Set(g * v, n); a3.Set(g * g * v, n);
            band.Set(rb * wiperC * k / norm, n);
        }

        public void Flush() { Level.Flush(ref s1); Level.Flush(ref s2); }
        public void Clear() => s1 = s2 = 0;

        public double Tick(double v)
        {
            double t = v - s2, cross = a2.Tick();
            double bp = a1.Tick() * s1 + cross * t;
            double lp = s2 + cross * s1 + a3.Tick() * t;
            s1 = 2 * bp - s1; s2 = 2 * lp - s2;
            return v + band.Tick() * bp;
        }
    }
}
