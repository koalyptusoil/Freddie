using Freddie.Dsp;

namespace Freddie.App;

// The same action supplies the hover hint and handles the click.
sealed record PedalAction(PedalDefinition Pedal, EffectOverlay? Overlay = null, DiChoice? Choice = null)
{
    public string Hint(Settings sound) => Choice?.Hint ?? Overlay?.Pedal.SettingsHint ?? Pedal.SwitchHint(sound);
}

sealed partial class AmpWindow
{
    void Stomp() => sound = PedalLayout.For(sound.Di).Di.Pedal.Toggle(sound);

    bool ActivatePedal(string key)
    {
        var board = PedalLayout.For(sound.Di);
        var action = board.ActionFor(key);
        if (action == null) return false;
        if (action.Overlay != null) SetOverlay(action.Overlay);
        else if (action.Choice != null) OpenDiMenu(action.Choice, board);
        else
        {
            sound = action.Pedal.Toggle(sound);
            Draw();
        }
        return true;
    }
}
