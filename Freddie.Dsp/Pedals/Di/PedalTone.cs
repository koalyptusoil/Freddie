namespace Freddie.Dsp;

// BDI IC4C and Bsebby IC5.2 share a Baxandall network, with different
// feedback capacitors across their 1M virtual-ground feedback resistors.
internal sealed class PedalTone(int rate, double feedbackFarads, Parts p, bool bdi)
{
    readonly double cin = 2.0 * rate * p.C(bdi ? 25 : 22, 100e-9), cf = 2.0 * rate * feedbackFarads;
    readonly Arm bass = new(rate, p.C(bdi ? 16 : 23, 22e-9), p.C(bdi ? 15 : 24, 22e-9), p.R(bdi ? 404 : 29, 10000), true);
    readonly Arm treble = new(rate, p.C(bdi ? 21 : 25, 10e-9), p.C(bdi ? 20 : 26, 10e-9), p.R(bdi ? 14 : 30, 3300), false);
    double inputCap, feedbackCap;
    double lastBass = double.NaN, lastTreble = double.NaN;
    double a, b, c, d, det;
    Ramp bassPot, treblePot;

    public void Configure(double bassPosition, double treblePosition, int n)
    {
        bassPot.Set(bassPosition, n);
        treblePot.Set(treblePosition, n);
    }

    public void Flush()
    {
        Level.Flush(ref inputCap);
        Level.Flush(ref feedbackCap);
        bass.Flush(); treble.Flush();
    }

    public void Clear()
    {
        inputCap = feedbackCap = 0;
        bass.Clear(); treble.Clear();
    }

    public double Tick(double input)
    {
        // Re-solve the conductance matrix through every step of a knob
        // ramp. Between edits only the capacitor sources change.
        double bassPosition = bassPot.Tick(), treblePosition = treblePot.Tick();
        if (bassPosition != lastBass || treblePosition != lastTreble)
        {
            bass.SetPosition(lastBass = bassPosition);
            treble.SetPosition(lastTreble = treblePosition);
            a = cin + bass.A + treble.A;
            b = bass.B + treble.B;
            c = bass.C + treble.C;
            d = cf + 1e-6 + bass.D + treble.D;
            det = a * d - b * c;
        }
        bass.Prepare();
        treble.Prepare();
        double u = cin * (input - inputCap) - bass.U - treble.U;
        double v = cf * feedbackCap - bass.V - treble.V;
        double left = (u * d - b * v) / det, right = (a * v - u * c) / det;
        inputCap = 2 * (input - left) - inputCap;
        feedbackCap = 2 * right - feedbackCap;
        bass.Commit(left, right);
        treble.Commit(left, right);
        return right;
    }

    // Each pot half has a series capacitor (treble) or parallel capacitor
    // and fixed series resistor (bass). Reduce both ends to Norton form.
    sealed class Arm(int rate, double leftCap, double rightCap, double wiperR, bool parallel)
    {
        readonly double zl = 1 / (2.0 * rate * leftCap), zr = 1 / (2.0 * rate * rightCap), ground = 1 / wiperR;
        double hl, hr, gl, gr, el, er, wl, wr, offset, fl = 1, fr = 1;
        public double A, B, C, D, U, V;
        public void Flush()
        {
            Level.Flush(ref hl);
            Level.Flush(ref hr);
        }

        public void Clear() => hl = hr = 0;
        public void SetPosition(double t)
        {
            double l = 100e3 * (1 - t), r = 100e3 * t;
            if (parallel)
            {
                fl = l / (zl + l); fr = r / (zr + r);
                gl = 1 / (10000 + fl * zl); gr = 1 / (10000 + fr * zr);
            }
            else
            {
                gl = 1 / (zl + l); gr = 1 / (zr + r);
            }
            double sum = gl + gr + ground;
            wl = gl / sum; wr = gr / sum;
            A = gl * (1 - wl); B = -gl * wr;
            C = ground * wl; D = ground * wr;
        }

        public void Prepare()
        {
            el = fl * hl; er = fr * hr;
            offset = -wl * el - wr * er;
            U = -gl * (el + offset);
            V = ground * offset;
        }

        public void Commit(double left, double right)
        {
            double w = wl * left + wr * right + offset;
            double il = gl * (left - w - el), ir = gr * (right - w - er);
            if (parallel)
            {
                hl = 2 * (left - w - 10000 * il) - hl;
                hr = 2 * (right - w - 10000 * ir) - hr;
            }
            else
            {
                hl += 2 * zl * il;
                hr += 2 * zr * ir;
            }
        }
    }
}
