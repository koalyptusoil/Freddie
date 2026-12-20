using Freddie.App;
using Freddie.Dsp;
using SkiaSharp;
using static TestAssert;

static class MeterUpdateTests
{
    public static void Run()
    {
        using var art = new PanelArt();
        using var frame = new SKBitmap(PanelArt.W, PanelArt.H);
        using var reference = new SKBitmap(PanelArt.W, PanelArt.H);
        using var canvas = new SKCanvas(frame);
        using var full = new SKCanvas(reference);
        var clean = new Display(new(), "Clean", CabinetLabel.Studio, "Live", "", Live: true);
        foreach (var data in new[] { clean, clean with { View = RigView.Stompboxes },
            clean with { View = RigView.Stompboxes, Sound = new() { Di = DiModel.MeowglassBsebby } },
            clean with { View = RigView.Post, Eq = new EqView() } })
        {
            art.Draw(canvas, data);
            var loud = data with { In = 1.2f, Out = 1, LimiterLight = true, Reduction = 15.2f, ReductionPeak = 20 };
            foreach (var next in new[] { loud, loud with { Out = .2f, Reduction = 1.5f }, data })
            {
                if (!PanelArt.CanUpdateMeters(data, next)) throw new Exception("Unexpected full repaint");
                art.DrawMeters(canvas, next);
                art.Draw(full, next);
                if (!reference.GetPixelSpan().SequenceEqual(frame.GetPixelSpan()))
                    throw new Exception($"Meter pixels changed in {data.View} at {next.Out}");
            }
        }
        Check(!PanelArt.CanUpdateMeters(clean, clean with { Format = "New device" }) &&
              !PanelArt.CanUpdateMeters(clean, clean with { Sound = new Settings(Gain: 5) }) &&
              !PanelArt.CanUpdateMeters(clean, clean with { View = RigView.Tuner }),
            "meter refresh matches full rack pixels and invalidates on control, status or view changes");
    }
}
