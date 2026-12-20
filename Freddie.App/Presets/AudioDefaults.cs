using Freddie.Audio;
using Freddie.Dsp;
using System.Text.Json;

namespace Freddie.App;

// Read legacy per-user audio preferences only when initializing a session
// or when the worker cannot read it. Never mutate the saved platform choice.
static class AudioDefaults
{
    public static AudioConfig LegacyAudio()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Freddie", "audio.json");
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<AudioConfig>(File.ReadAllText(path)) is
                { Frames: >= 0 and <= 65536, Rate: >= 8000 and <= 192000, Driver.Length: > 0 } saved && Oversampling.Valid(saved.Oversampling) && Enum.IsDefined(saved.Processing)) return saved;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return new AppSettings().Audio;
    }

    public static AudioConfig ForPlatform(AudioConfig config)
    {
        if (!OperatingSystem.IsLinux()) return config;
        if (Environment.GetEnvironmentVariable("PIPEWIRE_LATENCY")?.Split('/') is [var size, var rate] &&
            int.TryParse(size, out int frames) && frames is > 0 and <= 65536 && int.TryParse(rate, out int hz) && hz is >= 8000 and <= 192000)
            return config with { Driver = AudioConfig.PipeWire, Frames = frames, Rate = hz };
        return config with { Driver = AudioConfig.PipeWire };
    }
}
