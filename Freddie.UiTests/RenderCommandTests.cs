using Freddie.App;
using Freddie.Dsp;
using static TestAssert;

static class RenderCommandTests
{
    public static void Run()
    {
        var folder = Directory.CreateTempSubdirectory("Freddie-render-");
        try { Verify(new FactoryPresets(folder.FullName)); }
        finally { folder.Delete(true); }
    }

    static void Verify(FactoryPresets factory)
    {
        var rig = new AnalogProfile();
        var settings = new Settings(Gain: 6);
        ToneDocument Load(string _) => new(new(settings, "saved.wav"), 8, rig);
        RenderOptions Options(params string[] args) => RenderCommand.Parse(args, Load, factory);

        var fromSession = Options("--settings", "session");
        Check(fromSession == new RenderOptions(settings, "saved.wav", 8, rig),
            "rendering a session keeps its IR, oversampling and analog settings");
        Check(Options("--ir", "off", "--oversampling", "AUTO", "--settings", "session") ==
              Options("--settings", "session", "--ir", "off", "--oversampling", "auto") &&
              Options("--oversampling", "auto", "--settings", "session").Oversampling == 0,
            "explicit render options override a session in either order");
        Check(Options("--settings", "session", "--preset", "studio clean") == Options() &&
              Options("--preset", "Studio Clean", "--settings", "session") == fromSession,
            "the last source replaces the entire saved tone");
        Check(Options("--ir", "first.wav", "--settings", "session", "--ir", "off", "--preset", "Studio Clean").IR == "off",
            "the last explicit IR survives a change of preset");
        File.WriteAllText(factory.FilePath(0), """{"Gain":8}""");
        Check(Options("--preset", "Studio Clean").Sound.Gain == 8, "offline factory recall reads the edited JSON");
        var flat = PresetJson.Tone("{}", "current.wav", _ => throw new Exception("Unexpected IR resolution"));
        var wrapped = PresetJson.Tone("""{"Sound":{}}""", "current.wav", path => path);
        Check(flat.Tone.IR == "current.wav" && wrapped.Tone.IR == null,
            "only a flat preset inherits the working cabinet");
    }
}
