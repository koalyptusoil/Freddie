using System.Numerics;
using Freddie.Localization;

namespace Freddie.Dsp;

// The host supplies mono impulses at the requested rate. Inches are radial
// close-mic positions. A null position means the separate port capture.
public interface ICabinetSources
{
    bool HasMeasurements => true;
    float[] Speaker(SpeakerBox box, Microphone mic, int? inches, int rate);
    float[] Room(StudioWall wall, int rate);
}

/// <summary>Control-thread compiler. Reuse per editor and sample rate, never
/// concurrently. Only the final mono FIR travels to the audio process.</summary>
public sealed class CabinetDesigner
{
    readonly ICabinetSources source;
    readonly int rate, size;
    readonly FourierPlan fft;
    readonly Complex[] work, sum;
    readonly Dictionary<(Microphone, int?), double[]> spectra = new();
    readonly Dictionary<StudioWall, Complex[]> rooms = new();
    SpeakerBox box;

    public CabinetDesigner(ICabinetSources source, int rate)
    {
        if (rate is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(rate));
        this.rate = rate;
        this.source = source;
        // Leave room for 125 ms of speaker, relative mic delay and the
        // measured 110 ms of studio reflections without circular wrap.
        size = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Ceiling(rate * .25));
        fft = new(size);
        work = new Complex[size];
        sum = new Complex[size / 2 + 1];
    }

    public float[] Render(CabDesign design)
    {
        design.Validate();
        if (box != design.Box) { spectra.Clear(); box = design.Box; }
        Array.Clear(sum);
        double blend = design.Dual ? design.Blend : 0;
        // Remove common propagation time. Delay only the later arrival, even
        // when manual trim makes B arrive first. Soloing adds no delay.
        double delay = blend is 0 or 1 ? 0 : design.DelayMs * .001 +
            (design.Align ? 0 : (design.B.DistanceCm - design.A.DistanceCm) / 34300);
        if (blend < 1) AddMic(design, design.A, 1 - blend, Math.Max(0, -delay));
        if (blend > 0) AddMic(design, design.B, design.Invert ? -blend : blend, Math.Max(0, delay));

        if (design.Room > 0)
        {
            if (!rooms.TryGetValue(design.Wall, out var room))
            {
                Transform(source.Room(design.Wall, rate));
                rooms[design.Wall] = room = work[..sum.Length];
            }
            // The room recordings contain reflections only. Preserve the
            // direct arrival and never normalize away intentional cancellation.
            for (int k = 0; k < sum.Length; k++) sum[k] *= 1 + room[k] * (.16 * design.Room);
        }
        sum.CopyTo(work, 0);
        for (int k = 1; k < size / 2; k++) work[size - k] = Complex.Conjugate(sum[k]);
        fft.Transform(work, inverse: true);
        int count = (int)Math.Ceiling(rate * (design.Room > 0 ? .24 : .13));
        var impulse = new float[count];
        int fade = rate / 200;
        for (int i = 0; i < count; i++)
        {
            double tail = i < count - fade ? 1 : .5 - .5 * Math.Cos(Math.PI * (count - 1 - i) / fade);
            impulse[i] = (float)(work[i].Real * tail / size);
        }
        return impulse;
    }

    void Transform(float[] impulse)
    {
        if (impulse.Length == 0 || impulse.Length > size / 2)
            throw new InvalidDataException(Locale.Get("wave.invalidImpulse"));
        for (int i = 0; i < impulse.Length; i++) work[i] = impulse[i];
        Array.Clear(work, impulse.Length, size - impulse.Length);
        fft.Transform(work);
    }

    double[] Spectrum(Microphone mic, int? inches)
    {
        if (spectra.TryGetValue((mic, inches), out var found)) return found;
        Transform(source.Speaker(box, mic, inches, rate));
        var log = new double[sum.Length];
        for (int i = 0; i < log.Length; i++) log[i] = Math.Log(Math.Max(1e-7, work[i].Magnitude));
        return spectra[(mic, inches)] = log;
    }

    void AddMic(CabDesign d, MicPlacement mic, double level, double delay)
    {
        double inches = Math.Abs(mic.Position) * d.RadiusCm / 2.54;
        bool measured = d.Measured && source.HasMeasurements;
        double position = measured ? Math.Min(inches, 3) : 0;
        int first = (int)position;
        double fraction = position - first;
        var key = measured ? mic.Mic : default;
        var left = Spectrum(key, first);
        var right = fraction == 0 ? left : Spectrum(key, first + 1);
        double port = d.Ported ? d.Port : 0;
        var vent = measured && port > 0 ? Spectrum(key, null) : null;
        var response = new MicResponse(d, mic, inches, measured);
        for (int k = 0; k < sum.Length; k++)
        {
            double hz = (double)k * rate / size;
            double log = Level.Blend(left[k], right[k], fraction) + response.LogGain(hz);
            if (port > 0)
            {
                double ventLog = vent != null ? vent[k] : left[k] + response.LogPort(hz);
                // Keep the pressure contribution of the port independent of
                // the close-mic attenuation at the rim.
                log = Math.Log(Level.Blend(Math.Exp(log), Math.Exp(ventLog), port));
            }
            work[k] = log;
            if (k > 0 && k < size / 2) work[size - k] = log;
        }

        // Minimum phase from the real cepstrum. Interpolate dB, not samples
        // with unrelated phase. Keep DC and Nyquist quefrencies undoubled.
        fft.Transform(work, inverse: true);
        work[0] /= size;
        work[size / 2] /= size;
        for (int i = 1; i < size / 2; i++) work[i] = 2 * work[i].Real / size;
        Array.Clear(work, size / 2 + 1, size / 2 - 1);
        fft.Transform(work);
        double slope = -Math.Tau * delay * rate / size;
        for (int k = 0; k < sum.Length; k++)
            sum[k] += level * Complex.FromPolarCoordinates(Math.Exp(work[k].Real), work[k].Imaginary + k * slope);
    }
}
