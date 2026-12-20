namespace Freddie.Dsp;

// Smooth, level-compensated voicing relative to the close-mic anchors.
// These are listening controls, not polar measurements of individual mics.
internal readonly struct MicResponse
{
    const double LogPerDb = .11512925464970229;
    readonly double low, presence, air, angle, edge, distance, portHz;

    public MicResponse(CabDesign d, MicPlacement mic, double inches, bool measured)
    {
        // Measured WAVs already encode the microphone and the first three
        // inches of radial travel. The modeled bases are pre-voiced mixes.
        var (proximity, bass, peak, top, rejection) = mic.Mic switch
        {
            Microphone.SM57 => (5.5, -3.0, 4.0, 1.5, 9.0),
            Microphone.MD421 => (4.0, .5, 2.0, -.5, 7.0),
            Microphone.RE20 => (.8, 1.5, -.8, -1.5, 6.0),
            _ => (4.5, 1.0, .5, 4.0, 5.0)
        };
        double reference = measured ? 2.54 : 5;
        double relative = (mic.DistanceCm - reference) / (mic.DistanceCm + 4);
        low = (measured ? 0 : bass) - proximity * relative;
        presence = measured ? 0 : peak;
        air = measured ? 0 : top;
        distance = -2 * relative;
        angle = -rejection * Math.Pow(Math.Sin(mic.Angle * Math.PI / 180), 2);
        edge = measured ? -2.4 * Math.Max(0, inches - 3) : -12 * (mic.Position * mic.Position - .1);
        portHz = d.Box == SpeakerBox.Deep115 ? 46 : 56;
    }

    static double Shelf(double hz, double knee) => hz * hz / (hz * hz + knee * knee);
    static double Bell(double hz, double center, double q)
    {
        double a = hz * center, b = (hz * hz - center * center) * q;
        return a * a / (a * a + b * b);
    }

    public double LogGain(double hz) => LogPerDb * (
        low * (1 - Shelf(hz, 185)) + presence * Bell(hz, 4500, 1.15)
        + air * Shelf(hz, 6500) + angle * Shelf(hz, 3400)
        + edge * (.7 * Shelf(hz, 2400) + .3 * Bell(hz, 3200, 1.2))
        + distance * Shelf(hz, 1600));

    public double LogPort(double hz) =>
        LogPerDb * (6 * Bell(hz, portHz, 1.1) - 24 * Shelf(hz, 220) - 18 * Shelf(hz, 900));
}
