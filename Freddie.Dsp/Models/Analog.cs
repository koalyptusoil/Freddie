using System.Runtime.CompilerServices;
using Freddie.Localization;

namespace Freddie.Dsp;

/// <summary>One physical rig per stream. Seed 0 uses the schematic values.
/// A nonzero seed builds a repeatable set of component variations.</summary>
public sealed record AnalogProfile(double AmpRail = 16.5, double BdiSupply = 9,
    double BsebbySupply = 9, int ToleranceSeed = 0)
{
    public void Validate()
    {
        if (!(AmpRail >= 12 && AmpRail <= 18 && BdiSupply >= 7 && BdiSupply <= 10 &&
              BsebbySupply >= 7 && BsebbySupply <= 10))
            throw new ArgumentException(Locale.Get("dsp.rails"));
    }
}

// Deterministic by board and designator, independent of object creation order,
// patch, sample rate and worker. The same part always has the same value.
internal readonly struct Parts(int seed, int board)
{
    public double R(int id, double value, double tolerance = .05) => Part(id, value, tolerance);
    public double C(int id, double value, double tolerance = .10) => Part(id + 10000, value, tolerance);
    public double Device(int id, double value, double tolerance) => Part(id + 20000, value, tolerance);
    double Part(int id, double value, double tolerance)
    {
        if (seed == 0) return value;
        uint x = unchecked((uint)seed * 0x9e3779b9u + (uint)(board * 100000 + id));
        x = unchecked((x ^ (x >> 16)) * 0x7feb352du);
        x = unchecked((x ^ (x >> 15)) * 0x846ca68bu);
        x ^= x >> 16;
        return value * (1 + tolerance * (2.0 * x / uint.MaxValue - 1));
    }
}

internal static class Analog
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Swing(double volts, double peak, double knee)
    {
        if (Math.Abs(volts) <= knee) return volts;
        return Saturate(volts, peak, knee);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static double Saturate(double volts, double peak, double knee)
    {
        double over = Math.Abs(volts) - knee;
        double width = peak - knee;
        return Math.CopySign(knee + width * over / Math.Sqrt(width * width + over * over), volts);
    }
}

// Voltages are relative to bias. Headroom estimates and operating conditions
// are in MODEL-AUDIT.md. Keep independent state even for channels in one IC.
internal readonly record struct Device(double Gbw, double Slew, double Peak, double Knee)
{
    public static Device Tl07(double rail)
    {
        double peak = rail - Math.Clamp(.8 + .044 * rail, 1, 1.55);
        return new(3e6, 13e6, peak, .86 * peak);
    }

    public static Device Rc4558(double rail) => new(4e6, 2.2e6, rail - 1, .86 * (rail - 1));

    public double Limit(double v, double previous, double step) =>
        Math.Clamp(Analog.Swing(v, Peak, Knee), previous - step, previous + step);
}

internal struct OpAmp
{
    readonly Device chip;
    readonly double step, memory, lag;
    double prior, y;

    public OpAmp(int rate, Device chip, double noiseGain = 1)
    {
        this.chip = chip;
        step = chip.Slew / rate;
        // Exact dominant pole for a linearly interpolated target between samples.
        // Avoid a bilinear-transform pole near z=-1 for MHz unity followers.
        double dt = 2 * Math.PI * chip.Gbw / (rate * noiseGain);
        memory = Math.Exp(-dt);
        lag = (1 - memory) / dt - memory;
    }

    public void Flush()
    {
        Level.Flush(ref prior);
        Level.Flush(ref y);
    }

    public void Clear() => prior = y = 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Tick(double target)
    {
        double v = Analog.Swing(target, chip.Peak, chip.Knee);
        double next = v + memory * (y - v) + lag * (prior - v);
        prior = v;
        double delta = next - y;
        return y += delta > step ? step : delta < -step ? -step : delta;
    }
}

// Non-inverting pedal gain stages. Solve the finite-GBW amplifier and its RC
// feedback together. During clipping the capacitors see the actual output,
// so their stored charge follows the circuit back out of overload.
internal sealed class FeedbackAmp
{
    readonly Device chip;
    readonly double step, inverseGain, gf, gc, z;
    double series, feedback, y;
    double lastResistance = double.NaN, g, sum, denominator;

    public FeedbackAmp(int rate, Device device, double resistor, double capacitor, double seriesCap = 0)
    {
        chip = device;
        step = chip.Slew / rate;
        inverseGain = rate / (2 * Math.PI * chip.Gbw);
        gc = 2 * rate * capacitor;
        gf = gc + 1 / resistor;
        z = seriesCap == 0 ? 0 : 1 / (2 * rate * seriesCap);
    }

    public void Flush()
    {
        Level.Flush(ref series);
        Level.Flush(ref feedback);
        Level.Flush(ref y);
    }

    public void Clear() => y = series = feedback = 0;

    public double Tick(double input, double resistance)
    {
        // Dominant pole dy/dt = 2*pi*GBW*(V+ - V-), implicit Euler.
        // Trapezoidal companion models for both passive capacitors.
        if (lastResistance != resistance)
        {
            lastResistance = resistance;
            g = 1 / (resistance + z);
            sum = gf + g;
            denominator = gf + inverseGain * sum;
        }
        double source = gc * feedback - g * series;
        double linear = (sum * (input + inverseGain * y) + source) / denominator;
        y = chip.Limit(linear, y, step);
        double minus = (gf * y - source) / sum;
        feedback = 2 * (y - minus) - feedback;
        series += 2 * z * g * (minus - series);
        return y;
    }
}
