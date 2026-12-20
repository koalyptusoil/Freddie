using Freddie.Dsp;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    // The tuner has changing note data, overlays dim the entire rack, and
    // the input tooltip includes a peak readout in the footer.
    internal static bool CanUpdateMeters(Display previous, Display next) =>
        next.View != RigView.Tuner && next.Overlay == null && next.Hover != Dial.InputGain &&
        previous == next with
        {
            In = previous.In, Out = previous.Out, LimiterLight = previous.LimiterLight,
            Reduction = previous.Reduction, ReductionPeak = previous.ReductionPeak
        };

    // The window retains its bitmap between polls. Restore each meter from
    // its original faceplate before painting, including lamp glow and text.
    // In particular a level change needn't recalculate the entire EQ curve.
    internal void DrawMeters(SKCanvas canvas, Display data)
    {
        c = canvas;
        foreach (var dial in Dial.Levels)
        {
            c.Save();
            c.ClipRect(dial.X < W / 2 ? new SKRect(108, 106, 236, 129) : new SKRect(966, 76, 1106, 129));
            c.DrawBitmap(background, 0, 0);
            LevelControl(dial, data);
            c.Restore();
        }
        if (data.View == RigView.Post)
        {
            c.Save();
            c.ClipRect(new SKRect(1086, 211, 1170, 446));
            c.DrawBitmap(eqCase, 0, StageTop);
            DrawEqOutput(data.Eq!, data.Sound.Eq.Trim, data.Out, data.LimiterLight);
            c.Restore();
        }
        else if (data.View == RigView.Stompboxes)
        {
            var (layout, plate) = boards[data.Sound.Di];
            foreach (var unit in layout.Units)
            {
                if (!unit.Pedal.ReductionMeter) continue;
                // The footswitch lamp glow starts at y=507 and must stay intact.
                var r = layout.ToRack(new(unit.X - 90, 482, 184, 25));
                c.Save();
                c.ClipRect(new SKRect((float)r.Left, (float)r.Top, (float)r.Right, (float)r.Bottom));
                c.DrawBitmap(plate, 0, StageTop);
                BeginBoard(layout);
                PedalMeter(data, unit.X);
                c.Restore();
                c.Restore();
            }
        }
    }
}
