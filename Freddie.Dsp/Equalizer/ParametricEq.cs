namespace Freddie.Dsp;

sealed class ParametricEq(int rate)
{
    struct Section
    {
        Ramp a1, a2, a3, dry, band, low;
        double s1, s2;
        int tail;
        bool active;

        public void Configure(EqBand b, bool enabled, int n, int sampleRate)
        {
            bool wasActive = active;
            active = enabled && b.Enabled && (!b.HasGain || b.Gain != 0);
            if (!active && !wasActive) return;
            var f = EqFilter.Design(b, sampleRate);
            if (active)
            {
                // Interpolate the state transition as a whole during sweeps.
                double v = 1 / (1 + f.G * (f.G + f.K));
                int ramp = wasActive || tail > 0 ? n : 0;
                a1.Set(v, ramp);
                a2.Set(f.G * v, ramp);
                a3.Set(f.G * f.G * v, ramp);
                if (ramp == 0) dry.Set(1, 0);
            }
            dry.Set(active ? f.Dry : 1, n);
            band.Set(active ? f.Band : 0, n);
            low.Set(active ? f.Low : 0, n);
            tail = active ? 0 : n;
        }

        public double Tick(double x)
        {
            if (!active && tail == 0) return x;
            double t = x - s2, cross = a2.Tick();
            double bp = a1.Tick() * s1 + cross * t;
            double lp = s2 + cross * s1 + a3.Tick() * t;
            s1 = 2 * bp - s1;
            s2 = 2 * lp - s2;
            // Prevent subnormal tails when a high-Q section decays into silence.
            if ((tail > 0 && --tail == 0) || (Math.Abs(s1) + Math.Abs(s2) < 1e-30)) s1 = s2 = 0;
            return dry.Tick() * x + band.Tick() * bp + low.Tick() * lp;
        }
    }

    readonly Section[] filters = new Section[8];
    Ramp trim;
    int tail;
    bool active;

    public void Configure(in EqSettings eq, int samples)
    {
        if (active && !eq.Enabled) tail = samples;
        active = eq.Enabled;
        trim.Set(active ? Level.Linear(eq.Trim) : 1, samples);
        for (int i = 0; i < filters.Length; i++)
            filters[i].Configure(eq[i], active, samples, rate);
    }

    public double Tick(double x)
    {
        if (!active && tail == 0) return x;
        if (tail > 0) tail--;
        for (int i = 0; i < filters.Length; i++) x = filters[i].Tick(x);
        return x * trim.Tick();
    }
}
