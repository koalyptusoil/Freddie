using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// Display labels only. Settings, patch names and --preset keep their original IDs.
// The two lists follow FactoryPresets.Originals and BassTuning.Tunings respectively.
static class FactoryLabels
{
    static readonly string[] presets =
    [
        Locale.Get("preset.studioClean"), Locale.Get("preset.deepPocket"), Locale.Get("preset.pickAttack"),
        Locale.Get("preset.gritGrowl"), Locale.Get("preset.slap"), Locale.Get("preset.warmDi"),
        Locale.Get("preset.meowglass")
    ];

    static readonly string[] tunings =
    [
        Locale.Get("tuning.standard4"), Locale.Get("tuning.standard5"), Locale.Get("tuning.standard6"),
        Locale.Get("tuning.dropD"), Locale.Get("tuning.halfStep"), Locale.Get("tuning.wholeStep"),
        Locale.Get("tuning.dropA")
    ];

    public static string Preset(int index) => presets[index];

    public static string Tuning(BassTuning tuning)
    {
        if (tuning == BassTuning.Chromatic) return Locale.Get("tuning.chromatic");
        for (int i = 0; i < BassTuning.Tunings.Count; i++)
            if (ReferenceEquals(tuning, BassTuning.Tunings[i])) return tunings[i];
        return tuning.Name;
    }
}
