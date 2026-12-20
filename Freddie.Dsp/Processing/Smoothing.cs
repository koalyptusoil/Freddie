using System.Runtime.CompilerServices;

namespace Freddie.Dsp;

internal static class Level
{
    // Recursive filters can decay into subnormal doubles and stay there
    // indefinitely. Only discard state far below the smallest float sample
    // (~1e-45), without changing the host thread's floating-point mode.
    internal const double Floor = 1e-120;
    public static void Flush(ref double state)
    {
        if (Math.Abs(state) < Floor) state = 0;
    }

    public static double Blend(double dry, double wet, double amount) => dry + amount * (wet - dry);

    public static double Linear(double db) => Math.Pow(10, db / 20);
    public static double Step(double ms, int rate) => 1 - Math.Exp(-1000 / (ms * rate));
}

// Linear ramps settle exactly, including when a stage is bypassed.
internal struct Ramp
{
    double value, target, delta;
    int remaining;
    public readonly bool IsAt(double endpoint) => remaining == 0 && value == endpoint;

    public void Set(double next, int samples)
    {
        if (samples == 0)
        {
            value = target = next;
            remaining = 0;
        }
        else if (target != next)
        {
            target = next;
            remaining = samples;
            delta = (target - value) / samples;
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Tick()
    {
        if (remaining > 0) value = --remaining == 0 ? target : value + delta;
        return value;
    }
}
