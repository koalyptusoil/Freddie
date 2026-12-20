namespace Freddie.Audio;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<WasapiMode>))]
public enum WasapiMode { Shared, Exclusive }

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<ProcessingMode>))]
public enum ProcessingMode { Auto, SingleThread, MultiCore }

public enum WindowsPath { None, SharedEngine, SharedFallback, SharedConversion, Exclusive }
public readonly record struct WindowsStreamInfo(WindowsPath Path, int CapturePeriod = 0, int RenderPeriod = 0);

public sealed record AudioConfig(string Driver, int Frames, int Rate, WasapiMode Mode = WasapiMode.Shared, int Oversampling = 0,
    ProcessingMode Processing = ProcessingMode.Auto)
{
    public Freddie.Dsp.AnalogProfile Analog { get; init; } = new();
    public const string PipeWire = "PipeWire / JACK", Windows = "Windows Audio (WASAPI)", Mac = "CoreAudio";
    public static string PlatformDriver => OperatingSystem.IsWindows() ? Windows : OperatingSystem.IsMacOS() ? Mac : PipeWire;
    public static readonly int[] CommonSizes = [32, 64, 128, 256, 512, 1024, 2048, 4096];
    public static readonly int[] Rates = [44100, 48000, 88200, 96000, 176400, 192000];
}

// Each ASIO driver exposes one duplex interface with its own frame constraints.
public sealed record AudioProfile(string Name, string[] Inputs, string[] Outputs, int[] Sizes, int Preferred = 0,
    int[]? InputRates = null, int[]? OutputRates = null);
