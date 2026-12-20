namespace Freddie.Dsp;

// A low-frequency excursion proxy and a much slower voice-coil power
// estimate. The wet path alone sees their gain loss. No nonlinear processing
// is paid for when the control is off.
sealed class SpeakerDynamics(int rate)
{
    readonly double cone = 1 - Math.Exp(-Math.Tau * 95 / rate);
    readonly double attack = 1 - Math.Exp(-1 / (.004 * rate));
    readonly double release = 1 - Math.Exp(-1 / (.070 * rate));
    readonly double heat = 1 - Math.Exp(-1 / (.65 * rate));
    double bass, travel, power;
    Ramp amount;
    int remaining;
    bool on;

    public void Set(double value, int samples)
    {
        amount.Set(value, samples);
        remaining = value > 0 || !on ? 0 : samples;
        on = value > 0;
        if (!on && remaining == 0) bass = travel = power = 0;
    }

    public double Tick(double x)
    {
        if (!on && remaining == 0) return x;
        bass += cone * (x - bass);
        double peak = bass * bass;
        travel += (peak > travel ? attack : release) * (peak - travel);
        power += heat * (x * x - power);
        Level.Flush(ref bass);
        Level.Flush(ref travel);
        Level.Flush(ref power);
        double y = x / (1 + amount.Tick() * (1.8 * travel + 1.2 * power));
        if (!on && --remaining == 0) bass = travel = power = 0;
        return y;
    }
}
