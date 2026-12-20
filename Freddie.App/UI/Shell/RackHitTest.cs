using Avalonia;
using Freddie.Dsp;

namespace Freddie.App;

// The viewbox has already mapped the pointer to logical rack coordinates.
// Hover, MIDI assignment and editing must all use the same regions.
readonly record struct RackHitTest(RigView View, DiModel Di, EffectOverlay? Overlay, int StringCount, bool Designer = false, bool MicB = false, bool Advanced = false)
{
    public Dial? FindDial(Point p)
    {
        if (Overlay != null) return Overlay.Dials.FirstOrDefault(k => k.Contains(p.X, p.Y));
        if (p.Y < PanelArt.StageTop) return Dial.Levels.FirstOrDefault(k => k.Contains(p.X, p.Y));
        return View switch
        {
            RigView.Stompboxes => PedalLayout.For(Di).FindDial(p),
            RigView.AmpCab when Designer && !Advanced => null,
            RigView.AmpCab when Designer => DesignerLayout.Dials(MicB).FirstOrDefault(k => k.Contains(p.X, p.Y)),
            RigView.AmpCab when Dial.Cabinet.Contains(p.X, p.Y) => Dial.Cabinet,
            RigView.AmpCab => Dial.Amp.FirstOrDefault(k => k.Contains(p.X, p.Y - PanelArt.AmpOffset)),
            _ => null
        };
    }

    public string? KeyAt(Point p)
    {
        if (Overlay != null) return Overlay.KeyAt(p);
        if (ViewTab.At(p) is { } tab) return tab.HitKey;
        if (p.Y < PanelArt.StageTop) return Hit.Header.FirstOrDefault(h => h.Contains(p.X, p.Y))?.Key;
        int number = PanelArt.PatchAt(p);
        if (number != 0) return $"patch{number}";
        return View switch
        {
            RigView.Tuner when PanelArt.StringAt(StringCount, p.X, p.Y) >= 0 => "focus",
            RigView.Tuner => Hit.Tuner.FirstOrDefault(h => h.Contains(p.X, p.Y))?.Key,
            RigView.Stompboxes => PedalLayout.For(Di).KeyAt(p),
            RigView.AmpCab when Designer => (Advanced ? DesignerLayout.Advanced : DesignerLayout.Main).FirstOrDefault(h => h.Contains(p.X, p.Y))?.Key,
            RigView.AmpCab => Hit.Amp.FirstOrDefault(h => h.Contains(p.X, p.Y - PanelArt.AmpOffset))?.Key
                ?? Hit.Cabinet.FirstOrDefault(h => h.Contains(p.X, p.Y))?.Key,
            _ => null
        };
    }
}
