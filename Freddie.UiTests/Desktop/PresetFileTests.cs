using Freddie.App;
using Freddie.Audio;
using Freddie.Dsp;
using static TestAssert;

static class PresetFileTests
{
    public static string VerifyCabinets(PresetLibrary files)
    {
        var factory = Path.Combine(BundledCabinets.Factory, "Studio 4x10.wav");
        var distributed = Directory.GetFiles(BundledCabinets.Bass, "*.wav", SearchOption.AllDirectories);
        Check(Impulses.Load(factory, 48000).SequenceEqual(Impulses.Studio(48000))
            && distributed.Length >= 70 && distributed.All(path => Impulses.Load(path, 48000).Length > 0),
            "Studio and the full packaged bass cabinet collection load from the build output");
        const string bassName = "Darwin's Cat - Modeled/Typical/8x10/8x10 - Closed.wav";
        string shipped = Path.GetFullPath(bassName, BundledCabinets.Bass);
        string old = "IRs/User/Bass Cabinets/" + bassName;
        var bundledPreset = Path.Combine(files.User, "Bundled.json");
        files.SaveTone(bundledPreset, new(), shipped);
        files.Save(new AppSettings { IR = factory, Patches = [new("Bass", new(), shipped), null, null, null] });
        using var saved = System.Text.Json.JsonDocument.Parse(File.ReadAllText(bundledPreset));
        Check(saved.RootElement.GetProperty("IR").GetString() == "bundled:Bass Cabinets/" + bassName
            && !File.ReadAllText(files.SettingsPath).Contains(AppContext.BaseDirectory)
            && files.Read().Patches[0]?.IR == shipped && files.Read().IR == factory
            && PresetLibrary.ReadTone(bundledPreset).IR == shipped, "bundled cabinets use portable IDs in presets, patches and sessions");
        File.WriteAllText(bundledPreset, System.Text.Json.JsonSerializer.Serialize(new { Sound = new Settings(), IR = "../" + old }));
        Check(PresetLibrary.ReadTone(bundledPreset).IR == shipped
            && BundledCabinets.Resolve(@"C:\old\" + old.Replace('/', '\\'), files.Root) == shipped
            && BundledCabinets.Resolve("IRs/Factory/Studio 4x10.wav", files.Root) == factory,
            "legacy relative, Windows and Studio paths find the installed cabinet");
        string personalCopy = Path.GetFullPath(old, files.Root);
        Directory.CreateDirectory(Path.GetDirectoryName(personalCopy)!);
        File.Copy(factory, personalCopy);
        Check(PresetLibrary.ReadTone(bundledPreset).IR == personalCopy, "a customized legacy file wins over the bundled version");
        try { BundledCabinets.Resolve("bundled:../outside.wav", files.Root); throw new Exception("Invalid bundled name accepted"); }
        catch (InvalidDataException) { Check(true, "bundled references stay inside the cabinet directory"); }
        return shipped;
    }

    public static void VerifyTuningValidation()
    {
        foreach (var invalid in new[] { new int[] { 28,33,38 }, [0,5,10,15], [28,33,32,43], [28,33,38,43,0], [28,33,38,99] })
        {
            try { new AppSettings { CustomTunings = [new BassTuning("Broken", invalid)] }.Validate(); throw new Exception("Invalid tuning accepted"); }
            catch (InvalidDataException) { }
        }
        Check(true, "invalid string counts, ranges and reversed targets rejected in JSON settings");
    }

    public static void VerifyPrecision(PresetLibrary files, string ir, string precisionFile)
    {
        File.WriteAllText(precisionFile, """{"Input":-0.4799999999999969,"Gain":3.456789,"Bass":-0.000001,"Mix":0.000009,"Eq":{"Band2":{"Hz":80,"Q":1.234567}}}""");
        var precise = PresetLibrary.ReadTone(precisionFile).Sound;
        files.SaveTone(precisionFile, precise, ir);
        var savedText = File.ReadAllText(precisionFile);
        var rounded = new Settings(Input: -.48, Gain: 3.45679, Mix: .00001) { Eq = new() { Band2 = new(80, 1.23457) } };
        Check(precise.Gain == 3.456789 && precise.Eq.Band2.Q == 1.234567 &&
            PresetLibrary.ReadTone(precisionFile) == new SavedTone(rounded, ir),
            "preset and EQ controls round only on write to five decimal places");
        Check(savedText.Contains("\"Input\": -0.48,") && savedText.Contains("\"Bass\": 0,") && savedText.Contains("\"Mix\": 0.00001,"),
            "preset JSON uses plain numbers without padded decimals, negative zero or exponents");
        files.SaveTone(precisionFile, rounded, ir);
        Check(File.ReadAllText(precisionFile) == savedText, "resaving a rounded preset leaves its JSON unchanged");
        files.Save(new AppSettings { Sound = precise, Patches = [new("Test", precise, ir), null, null, null] });
        var roundTrip = files.Read();
        Check(roundTrip.Sound == rounded && roundTrip.Patches[0] == new LivePatch("Test", rounded, ir),
            "session and live patch parameters use the same precision as presets");
    }

    public static (PresetLibrary Files, string IR) MoveLibrary(PresetLibrary files, string ir, Settings tone, AudioConfig pref, string moved)
    {
        files.SaveTone(Path.Combine(files.User, "My sound.json"), tone, ir);
        files.Save(new AppSettings { Audio = pref, IR = ir, Tuning = 1, Reference = 442, Input = "bass", Outputs = ["dac:playback_FL"] });
        files.Initialize();
        Check(files.Read().Audio == pref && File.ReadAllText(files.SettingsPath).Contains("IRs/User/On stage/Bass.WAV"), "settings persist with relative IR paths");
        Directory.Move(files.Root, moved);
        files = new PresetLibrary(moved);
        ir = Path.Combine(files.IRs, "User", "On stage", "Bass.WAV");
        var presetFile = Path.Combine(files.User, "My sound.json");
        Check(PresetLibrary.ReadTone(presetFile) == new SavedTone(tone, ir) && files.Read().IR == ir, "moving the library preserves preset and session IR links");
        var flat = Path.Combine(files.User, "Old.json");
        File.WriteAllText(flat, """{"Gain":6}""");
        Check(PresetLibrary.ReadTone(flat, ir) == new SavedTone(new Settings(Gain: 6), ir), "flat presets retain the active IR");
        return (files, ir);
    }
}
