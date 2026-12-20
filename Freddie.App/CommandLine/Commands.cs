using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

static class Commands
{
    public static int Run(string[] args)
    {
        if (args is [WorkerProtocol.Argument]) return WorkerHost.Run();
        if (args is ["--benchmark"]) return AudioBenchmark.Run(128);
        if (args is ["--benchmark", var size] && int.TryParse(size, out int frames))
            return AudioBenchmark.Run(frames);
        if (args.Length > 0 && args[0] == "--stress" && !OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException(Locale.Get("stress.platform"));
        if (args is ["--stress"]) return AudioStress.Run(10);
        if (args is ["--stress", var duration, ..] && int.TryParse(duration, out int seconds) && seconds is >= 5 and <= 3600)
        {
            ProcessingMode? mode = args switch
            {
                [_, _] => null,
                [_, _, "--processing", "auto"] => ProcessingMode.Auto,
                [_, _, "--processing", "single"] => ProcessingMode.SingleThread,
                [_, _, "--processing", "multi"] => ProcessingMode.MultiCore,
                _ => throw new ArgumentException(Locale.Get("stress.usage"))
            };
            return AudioStress.Run(seconds, mode);
        }
        if (args is ["--preview", var file])
        {
            using var panel = new PanelArt();
            using var picture = panel.Preview();
            using var stream = File.Open(file, FileMode.CreateNew);
            picture.Encode(stream, SkiaSharp.SKEncodedImageFormat.Png, 100);
            return 0;
        }
        if (args is ["--init-presets"])
        {
            PresetLibrary.Default.Initialize();
            Console.WriteLine(PresetLibrary.Default.Root);
            return 0;
        }
        if (args is ["--settings", var path])
        {
            PresetLibrary.WriteDefaults(path);
            return 0;
        }
        if (args.Length >= 3 && args[0] == "--render")
        {
            RenderCommand.Run(args[1], args[2], args.AsSpan(3));
            return 0;
        }

        Console.WriteLine(Locale.Get("cli.help"));
        foreach (var p in FactoryPresets.Originals) Console.WriteLine(p.Name);
        return args is ["--help"] ? 0 : 1;
    }
}
