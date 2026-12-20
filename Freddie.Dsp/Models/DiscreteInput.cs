namespace Freddie.Dsp;

// Clean Preamp 01, passive input and Operate on. Current laws reduced at
// setup so even the nonlinear feedback loop has a bounded callback cost.
internal sealed class DiscreteInput
{
    readonly RcNetwork jack;
    readonly double jfetLimit, mosBias, rail, mosLoss;
    readonly double sense, z, series, high, low, maxDelta, scale;
    readonly double[] pair = new double[1025];
    OnePole interstage, wiper;
    double history, cap;
    public double Tp1002 { get; private set; }
    public double Tp1003 { get; private set; }

    public DiscreteInput(int rate, double rail, Parts p)
    {
        this.rail = rail;
        jack = new(rate, 2, 2, new(-1, 1, p.R(1006, 47e3)), new(1, 2, Farads: p.C(1006, 22e-9)),
            new(2, 0, p.R(1009, 1e6)), new(2, 0, Farads: p.C(1007, 33e-12)));
        // Q1002 sets the follower current with R1011. Q1001 has a
        // matched source resistor. Work in AC volts about the trim point.
        double pinch = 2, beta = p.Device(1002, .0025, .15) / (pinch * pinch);
        double rs = p.R(1011, 499, .01);
        double u = 2 * pinch / (1 + Math.Sqrt(1 + 4 * beta * rs * pinch));
        double jfetCurrent = beta * u * u;
        jfetLimit = rail - pinch - p.R(1010, 499, .01) * jfetCurrent;
        // Q1003 near its ~20 mA operating point. Estimate local gm from
        // the service attenuation. Vth cancels when removing DC bias.
        double source = p.R(1013, 820);
        double mosLoad = 1 / source + 1.0 / 10000;
        double mosBeta = p.Device(1003, .25, .15);
        mosBias = Math.Sqrt(rail / (source * mosBeta));
        mosLoss = mosLoad / (2 * mosBeta);
        interstage = new(rate, p.C(1014, 1e-6) * 10000);
        wiper = new(rate, p.C(1104, 1e-9) * 2450); // VR1001A near noon

        // Q1008 and D1006/D1007 sink about one Vbe / R1021.
        double halfTail = .5 * .65 / p.R(1021, 768);
        double root = Math.Sqrt(halfTail / (p.Device(1006, .0025, .15) / (pinch * pinch)));
        double degeneration = halfTail * (p.R(1019, 100) + p.R(1020, 100));
        maxDelta = halfTail / (2 * rate * p.C(1027, 56e-12));
        z = 1 / (2 * rate * p.C(1025, 100e-6));
        double lower = p.R(1023, 150) + z;
        series = lower + p.R(1024, 11300);
        sense = lower / series;
        // Q1009 and Q1011/Q1012 run out of collector voltage at
        // different levels. Include the sink's Vbe across R1028.
        high = rail - .3;
        low = rail - .65 - .15;
        // If the two SST202 currents are I0*(1 +/- t), the differential
        // input is the difference of their square-root Vgs terms plus
        // source degeneration. Include R1024 feedback in this inverse.
        double Error(double t) => root * (Math.Sqrt(1 + t) - Math.Sqrt(1 - t)) +
                                  (degeneration + sense * maxDelta) * t;
        scale = (pair.Length - 1) / Error(1);
        for (int i = 1; i < pair.Length - 1; i++)
        {
            double a = 0, b = 1;
            for (int j = 0; j < 28; j++)
            {
                double t = (a + b) * .5;
                if (Error(t) < i / scale) a = t; else b = t;
            }
            pair[i] = (a + b) * .5 * maxDelta;
        }
        pair[^1] = maxDelta;
    }

    public void Flush()
    {
        jack.Flush();
        interstage.Flush();
        wiper.Flush();
        Level.Flush(ref history);
        Level.Flush(ref cap);
    }

    public double Tick(double input, double gain)
    {
        double gate = jack.Tick(Math.Clamp(input, -15.65, 15.65)); // D1001/2
        Tp1002 = Analog.Swing(gate, jfetLimit, jfetLimit - .9);
        // Solve Id = beta*(Vgs - Vth)^2 against R1013 and VR1001A.
        double over = mosBias + Tp1002;
        double v = Math.Min(rail - .2, over + mosLoss -
            Math.Sqrt(Math.Max(0, mosLoss * mosLoss + mosBias * mosBias + 2 * mosLoss * over)));
        Tp1003 = v - interstage.Low(v);
        double x = wiper.Low(Tp1003 * gain);
        double error = x - (sense * history + (1 - sense) * cap);
        double address = Math.Min(Math.Abs(error) * scale, pair.Length - 1);
        int index = Math.Min((int)address, pair.Length - 2);
        double delta = Math.CopySign(pair[index] + (address - index) * (pair[index + 1] - pair[index]), error);
        // Trapezoidal integration of the compensation and gain-leg
        // capacitors. Stop integrating into a saturated collector.
        double unclipped = history + delta;
        double y = Math.Clamp(unclipped, -low, high);
        history = y == unclipped ? y + delta : y;
        cap += 2 * z * (y - cap) / series;
        return y;
    }
}

// BR1001 is a forward-biased bridge, between C1030 and the Bright
// non-inverting input. Its finite bias current limits differential drive.
// Precompute the implicit diode and coupling capacitor solution.
internal sealed class InputBridge
{
    readonly double[] table = new double[2049];
    readonly double z, resistance, shunt, bias;
    double capacitor;
    public double Tp5 { get; private set; }

    public InputBridge(int rate, double rail, Parts parts)
    {
        z = 1 / (2 * rate * parts.C(1030, 220e-9));
        resistance = parts.R(1029, 1000);
        shunt = 1 / parts.R(1033, 100e3);
        bias = 2 / (parts.R(1030, 46400, .01) + parts.R(1031, 46400, .01));
        double current = (rail - .55) * bias, series = z + resistance;
        // Eliminate the two bias nodes using their mean drop and
        // the Shockley current split between the two bridge arms.
        for (int i = 1; i < table.Length; i++)
        {
            double input = i / 32.0;
            double left = 0, right = input;
            for (int j = 0; j < 32; j++)
            {
                double b = .5 * (left + right);
                double a = (input - b * series * (shunt + bias)) / (1 + series * bias);
                double available = current * Math.Tanh((a - b) / .072);
                if (b * shunt + .5 * (a + b) * bias > available) right = b; else left = b;
            }
            table[i] = (left + right) * .5;
        }
    }

    public void Flush() => Level.Flush(ref capacitor);

    public double Tick(double x)
    {
        double drive = x - capacitor;
        double u = Math.Min(Math.Abs(drive) * 32, table.Length - 1);
        int k = Math.Min((int)u, table.Length - 2);
        double y = Math.CopySign(table[k] + (u - k) * (table[k + 1] - table[k]), drive);
        double i = (y * (shunt + bias) + drive * bias) / (1 + (z + resistance) * bias);
        capacitor += 2 * z * i;
        Tp5 = drive - z * i;
        return y;
    }
}
