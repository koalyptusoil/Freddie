using System.Runtime.CompilerServices;

namespace Freddie.Dsp;

// Clean Preamp 01 rev 3.3. Magnitudes only, with the overall phase
// inversions omitted. Keep the signal in volts between test points.
internal sealed class CleanPreamp
{
    const double TestInput = .0775, Tp5 = 2.34, Tp6 = 2.2, Tp7 = .825, Tp8 = 2.87, Tp12 = .513;
    readonly double mixerGain; // R1055 / R1053
    static readonly double NoonGain = Level.Linear(9); // halfway from -12 to +30
    static readonly double NominalMaster = Level.Linear(-3);
    static readonly double OutputScale = TestInput * NoonGain * NominalMaster / (Tp12 * SignalChain.VoltsPerFullScale);
    readonly ToneNetwork eq;
    readonly DiscreteInput discrete;
    readonly InputBridge bridge;
    readonly double brightGain;
    OnePole brightFilter, deepFilter;
    OpAmp brightAmp, gainAmp, volumeAmp, mixerAmp, deepAmp;
    Ramp front, feedback, volume, trim, bright, deep;
    // AC test points for circuit regression measurements.
    internal double Tp1002 => discrete.Tp1002;
    internal double Tp1003 => discrete.Tp1003;
    internal double Tp1005 => bridge.Tp5;
    internal double Tp1006 { get; private set; }
    internal double Tp1007 { get; private set; }
    internal double Tp1008 { get; private set; }
    internal double Tp1012 { get; private set; }

    public CleanPreamp(int rate, AnalogProfile profile)
    {
        var p = new Parts(profile.ToleranceSeed, 1);
        var tl = Device.Tl07(profile.AmpRail);
        discrete = new(rate, profile.AmpRail, p);
        bridge = new(rate, profile.AmpRail, p);
        mixerGain = p.R(1055, 100e3) / p.R(1053, 15e3);
        double brightR = p.R(1032, 5600);
        brightGain = p.R(1034, 11300) / brightR;
        brightFilter = new(rate, brightR * p.C(1031, 4.7e-9));
        deepFilter = new(rate, (p.R(1065, 26700, .01) + p.R(1066, 26700, .01)) * p.C(1065, 22e-9));
        brightAmp = new(rate, tl, 1 + brightGain);
        gainAmp = new(rate, tl, 1 + Tp7 / Tp6);
        volumeAmp = new(rate, tl, 2);
        mixerAmp = new(rate, tl, 1 + mixerGain);
        deepAmp = new(rate, tl, 2);
        eq = new(rate, tl, p);
    }

    public void Configure(Settings s, int ramp)
    {
        // VR1001A drives the discrete amplifier. VR1001B sets U1002B
        // feedback after Bright. Split dB changes equally around the service
        // point until the 10k / 10k feedback ratio reaches unity.
        double relative = Level.Linear(s.Gain) / NoonGain;
        double b = Math.Min(1, Tp7 / Tp6 * Math.Sqrt(relative));
        // VR1001A effective noon fraction inferred from TP1003 and TP1005.
        const double noon = Tp5 / (.073 * (1 + 11300.0 / 150));
        front.Set(SignalChain.VoltsPerFullScale * noon * relative * (Tp7 / Tp6) / b, ramp);
        feedback.Set(b, ramp);
        // VR1006 and R1051 feed U1005A. Preserve the top of Freddie's
        // existing range with linear trim beyond the physical pot stop.
        double master = Level.Linear(s.Master) / NominalMaster * Tp8 / (Tp7 * (100.0 / 15));
        double physical = Math.Min(master, 25.0 / 22);
        volume.Set(physical, ramp);
        trim.Set(OutputScale * master / physical, ramp);
        bright.Set(s.Bright ? brightGain : 0, ramp);
        deep.Set(s.Deep ? 1 : 0, ramp);
        eq.Configure(s, ramp);
    }

    public void Flush()
    {
        discrete.Flush(); bridge.Flush();
        brightFilter.Flush(); deepFilter.Flush();
        brightAmp.Flush(); gainAmp.Flush(); eq.Flush();
        volumeAmp.Flush(); mixerAmp.Flush(); deepAmp.Flush();
    }

    public double Tick(double x) => Output(eq.Tick(Input(x)));

    // Independent sections only exchange voltages. Finishing one section
    // across a short block lets the CPU overlap successive samples, with
    // exactly the same per-component histories and parameter ramps.
    public void Process(Span<double> samples)
    {
        foreach (ref double x in samples) x = Input(x);
        foreach (ref double x in samples) x = eq.Tick(x);
        foreach (ref double x in samples) x = Output(x);
    }

    double Input(double x)
    {
        x = bridge.Tick(discrete.Tick(x, front.Tick()));
        x = Tp1006 = brightAmp.Tick(x + bright.Tick() * (x - brightFilter.Low(x)));
        return gainAmp.Tick(x * feedback.Tick()); // U1002B
    }

    double Output(double x)
    {
        Tp1007 = x;
        x = volumeAmp.Tick(x * volume.Tick()); // U1005A
        x = Tp1008 = mixerAmp.Tick(x * mixerGain); // U1005B
        x *= Tp12 / Tp8;
        x = Tp1012 = deepAmp.Tick(x + deep.Tick() * deepFilter.Low(x));
        return x * trim.Tick();
    }
}

internal struct OnePole(int rate, double seconds)
{
    readonly double a = 1 / (1 + 2 * rate * seconds);
    double state;
    public void Flush() => Level.Flush(ref state);
    public void Clear() => state = 0;
    public double Low(double x)
    {
        double y = state + a * (x - state);
        state = 2 * y - state;
        return y;
    }
}

internal sealed class ToneNetwork(int rate, Device tl, Parts p)
{
    const double R = 3740, Pot = 25000;
    readonly Branch lo = new(rate, p.C(1037, 220e-9), p.R(1040, 604, .01), p.C(1039, 3.3e-9), p.R(1039, 84500, .01));
    readonly Branch hi = new(rate, p.C(1042, 220e-9), p.R(1042, 604, .01), p.C(1044, 2.2e-9), p.R(1041, 84500, .01));
    readonly Branch treble = new(rate, p.C(1045, 68e-9), p.R(1043, 499, .01), 0, 0);
    OpAmp midAmp = new(rate, tl, 2), bassAmp = new(rate, tl, 2);
    OnePole feedback = new(rate, R * p.C(1046, 680e-12));
    readonly double bassC = p.C(1050, 68e-9) + p.C(1051, 68e-9);
    Ramp bassGain, bassAlpha;
    double bassState;

    public void Flush()
    {
        lo.Flush(); hi.Flush(); treble.Flush();
        feedback.Flush(); midAmp.Flush(); bassAmp.Flush();
        Level.Flush(ref bassState);
    }

    public void Configure(Settings s, int ramp)
    {
        lo.Set(s.LoMid, ramp);
        hi.Set(s.HiMid, ramp);
        treble.Set(s.Treble, ramp);

        // U1004B: solve the two pot ends with the wiper at virtual ground.
        // Multiply by both pot resistances to stay finite at either stop.
        const double g = 1.0 / 2490, b = 1.0 / 249000;
        double left = Pot * (.5 - .5 * s.Bass), right = Pot - left;
        double common = b * (1 + g * left) * (1 + g * right);
        double num = common + g * (1 + g * right);
        double den = common + g * (1 + g * left);
        double tau = bassC * (b * (2 * g * left * right + Pot) + g * Pot) / den;
        bassGain.Set(num / den - 1, ramp);
        bassAlpha.Set(1 / (1 + 2 * rate * tau), ramp);
    }

    public double Tick(double x)
    {
        // U1004A: both pot ends are at the same voltage V, so each
        // wiper sees a Thevenin resistance P*t*(1-t). Solve V once.
        double conductance = 0, memory = 0;
        lo.Prepare(ref conductance, ref memory);
        hi.Prepare(ref conductance, ref memory);
        treble.Prepare(ref conductance, ref memory);
        double v = (x + R * memory) / (1 + R * conductance);
        double current = lo.Commit(v) + hi.Commit(v) + treble.Commit(v);
        double y = midAmp.Tick(v + feedback.Low(R * current)); // U1004A, before Bass
        double lp = bassState + bassAlpha.Tick() * (y - bassState);
        bassState = 2 * lp - bassState;
        return bassAmp.Tick(y + bassGain.Tick() * lp); // U1004B
    }

    sealed class Branch(int rate, double seriesC, double resistor, double gyratorC, double gyratorR)
    {
        // U1003A/B input impedance after series capacitor:
        // R + (84500-R) * sRC / (1+sRC). Treble has only R and C.
        readonly double rc = 1 / (2 * rate * seriesC);
        readonly double a = 1 / (1 + 2 * rate * resistor * gyratorC);
        readonly double extra = gyratorC == 0 ? 0 : gyratorR - resistor;
        Ramp position;
        // Only the pot position changes the conductance. Keep capacitor
        // charge and offset updates at the full internal sample rate.
        double cap, slow, t = double.NaN, admittance, inputShare, offset;
        public void Set(double value, int ramp) => position.Set(.5 + .5 * value, ramp);

        public void Flush()
        {
            Level.Flush(ref cap);
            Level.Flush(ref slow);
        }

        void Update(double next)
        {
            t = next;
            admittance = 1 / (rc + resistor + (1 - a) * extra + Pot * t * (1 - t));
            inputShare = (1 - t) * admittance;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Prepare(ref double conductance, ref double memory)
        {
            double next = position.Tick();
            if (t != next) Update(next);
            offset = cap - (1 - a) * extra * slow;
            conductance += inputShare;
            memory += inputShare * offset;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Commit(double v)
        {
            double current = (v - offset) * admittance;
            cap += 2 * rc * current;
            slow += 2 * a * (current - slow);
            return current * t;
        }
    }
}
