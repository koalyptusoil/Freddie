using System.Runtime.Intrinsics;
using Freddie.Localization;

namespace Freddie.Dsp;

/// <summary>Build a fixed RC network once and reduce to a small state-space
/// filter. Nodes -1 and 0 are the input and AC ground respectively. Other
/// nodes start at 1. Follower=true connects the second terminal through an
/// ideal voltage follower, so no current is drawn from the sensing node.</summary>
internal sealed class RcNetwork
{
    public readonly record struct Part(int From, int To, double Ohms = 0, double Farads = 0, bool Follower = false);
    readonly double[] state, next, map, port;
    readonly Column[] columns;
    readonly record struct Column(Vector128<double> First, Vector128<double> Middle, Vector128<double> Last);

    public RcNetwork(int rate, int nodes, int output, params Part[] parts)
    {
        int count = parts.Count(p => p.Farads > 0) + 1;
        state = new double[count]; next = new double[count]; map = new double[count * count];
        port = new double[count];
        var m = new double[nodes, nodes + count];
        // Capacitor companion current = 2*fs*C*(Va - Vb - history).
        // Solve all RHS columns together for input and capacitor histories.
        int k = 0;
        foreach (var p in parts)
        {
            bool cap = p.Farads > 0;
            if (cap) k++;
            double g = cap ? 2 * rate * p.Farads : 1 / p.Ohms;
            Stamp(p.From, p.To, 1);
            if (!p.Follower) Stamp(p.To, p.From, -1);
            void Stamp(int node, int other, int sign)
            {
                if (node <= 0) return;
                m[node - 1, node - 1] += g;
                if (other > 0) m[node - 1, other - 1] -= g;
                if (other == -1) m[node - 1, nodes] += g;
                if (cap) m[node - 1, nodes + k] += sign * g;
            }
        }
        for (int i = 0; i < nodes; i++)
        {
            double pivot = m[i, i];
            if (Math.Abs(pivot) < 1e-15) throw new InvalidOperationException(Locale.Get("dsp.floatingNode"));
            for (int j = i; j < nodes + count; j++) m[i, j] /= pivot;
            for (int row = 0; row < nodes; row++)
            {
                if (row == i) continue;
                double f = m[row, i];
                for (int j = i; j < nodes + count; j++) m[row, j] -= f * m[i, j];
            }
        }
        for (int j = 0; j < count; j++)
        {
            double Voltage(int node) => node switch { -1 => j == 0 ? 1 : 0, 0 => 0, _ => m[node - 1, nodes + j] };
            map[j] = Voltage(output);
            port[j] = Voltage(1);
            k = 0;
            foreach (var p in parts)
            {
                if (p.Farads == 0) continue;
                k++;
                map[k * count + j] = 2 * (Voltage(p.From) - Voltage(p.To)) - (k == j ? 1 : 0);
            }
        }

        // Group independent output rows, never adjacent terms of a sum.
        // This preserves the original double-precision addition order even
        // on machines with only 128-bit SIMD. Pad just the missing rows.
        columns = count is >= 4 and <= 6 ? new Column[count] : [];
        for (int j = 0; j < columns.Length; j++)
        {
            double At(int row) => row < count ? map[row * count + j] : 0;
            columns[j] = new(Vector128.Create(At(0), At(1)), Vector128.Create(At(2), At(3)), Vector128.Create(At(4), At(5)));
        }
    }

    public void Flush()
    {
        for (int i = 1; i < state.Length; i++) Level.Flush(ref state[i]);
    }

    public void Clear() => Array.Clear(state);

    // Shared capacitors must appear first and in the same order in both networks.
    public void CopyCapacitorsFrom(RcNetwork source, int count)
    {
        source.state.AsSpan(1, count).CopyTo(state.AsSpan(1));
        state.AsSpan(count + 1).Clear();
    }

    // Before Tick, node 1 equals PortHistory + PortGain * input. This lets
    // a nonlinear device see the actual load of the downstream RC network.
    public double PortGain => port[0];
    public double PortHistory()
    {
        double value = 0;
        for (int i = 1; i < state.Length; i++) value += port[i] * state[i];
        return value;
    }

    public double Tick(double x)
    {
        // The input jack and several DI filters have two capacitors.
        // Read both histories before committing either new voltage.
        if (state.Length == 3)
        {
            double a = state[1], b = state[2];
            double y = map[0] * x + map[1] * a + map[2] * b;
            state[1] = map[3] * x + map[4] * a + map[5] * b;
            state[2] = map[6] * x + map[7] * a + map[8] * b;
            return y;
        }
        if (columns.Length > 0)
        {
            var first = Vector128<double>.Zero;
            var middle = Vector128<double>.Zero;
            var last = Vector128<double>.Zero;
            state[0] = x;
            for (int i = 0; i < columns.Length; i++)
            {
                var v = Vector128.Create(state[i]);
                ref readonly var c = ref columns[i];
                first += c.First * v;
                middle += c.Middle * v;
                last += c.Last * v;
            }
            state[1] = first[1];
            middle.CopyTo(state, 2);
            if (state.Length >= 5) state[4] = last[0];
            if (state.Length == 6) state[5] = last[1];
            return first[0];
        }
        state[0] = x;
        int k = 0;
        for (int i = 0; i < next.Length; i++)
        {
            double value = 0;
            for (int j = 0; j < state.Length; j++) value += map[k++] * state[j];
            next[i] = value;
        }
        next.AsSpan().CopyTo(state);
        return next[0];
    }
}
