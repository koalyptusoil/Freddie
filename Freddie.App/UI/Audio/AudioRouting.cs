using Freddie.Audio;
using Freddie.Localization;

namespace Freddie.App;

// Endpoint indices include the unconnected entry at 0. Rates in an
// AudioProfile, on the other hand, begin with the first real endpoint.
readonly record struct AudioRouting(AudioProfile Profile, WasapiMode Mode, int Input, int Left, int Right)
{
    public bool Shared => Profile.Name == AudioConfig.Windows && Mode == WasapiMode.Shared;
    public int OutputRate => MixRate(Left, Profile.OutputRates);

    public static bool CanResume(Ports ports, AudioSelection saved)
    {
        if (string.IsNullOrWhiteSpace(saved.Input)) return false;
        var profile = Array.Find(ports.Profiles, p => p.Name == saved.Audio.Driver);
        if (profile == null || !profile.Inputs.Contains(saved.Input) ||
            !saved.Outputs.All(profile.Outputs.Contains)) return false;
        // JACK allows manual patching and negotiates its own buffer size.
        return profile.Name == AudioConfig.PipeWire || (saved.Outputs.Length > 0 &&
            (saved.Audio.Frames == 0 || profile.Sizes.Contains(saved.Audio.Frames)));
    }

    static int MixRate(int selection, int[]? rates)
    {
        int index = selection - 1;
        return rates != null && index >= 0 && index < rates.Length ? rates[index] : 0;
    }

    public static (string? Left, string? Right) Outputs(AudioProfile profile, string[] saved, bool routingChosen)
    {
        string? first = saved.FirstOrDefault();
        if (first != null || routingChosen) return (first, saved.ElementAtOrDefault(1));
        if (profile.Name == AudioConfig.PipeWire)
        {
            first = profile.Outputs.FirstOrDefault(x => x.EndsWith(":playback_FL"));
            return (first, first?.Replace(":playback_FL", ":playback_FR"));
        }
        first = profile.Outputs.FirstOrDefault();
        return (first, first?.Replace("·   Ch 1", "·   Ch 2"));
    }

    public bool CanApply(bool start, bool changed, bool playing)
    {
        if ((!start && !changed) || Profile.Name == AudioConfig.PipeWire) return true;
        bool hasOutput = Left > 0 || Right > 0;
        bool needsInput = start || playing;
        return hasOutput && (!needsInput || Input > 0);
    }

    public string Warning(bool canApply, int hz, ProcessingMode processing, int cpuCount)
    {
        if (!canApply)
            return Left <= 0 && Right <= 0 ? Locale.Get("routing.noOutput") : Locale.Get("routing.noInput");
        if (Shared)
        {
            int inputHz = MixRate(Input, Profile.InputRates);
            int outputHz = MixRate(Left > 0 ? Left : Right, Profile.OutputRates);
            if (inputHz > 0 && outputHz > 0 && inputHz != outputHz)
                return Locale.Format("routing.rateMismatch", inputHz, outputHz);
            if (Math.Max(inputHz, outputHz) is > 0 and var match && match != hz)
                return Locale.Format("routing.preferredRate", match);
        }
        return processing == ProcessingMode.MultiCore && cpuCount == 1 ? Locale.Get("routing.singleCpu") : "";
    }
}
