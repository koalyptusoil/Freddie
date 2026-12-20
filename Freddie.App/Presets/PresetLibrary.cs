using Freddie.Audio;
using Freddie.Dsp;
using System.Text.Json;
using Freddie.Localization;

namespace Freddie.App;

sealed class PresetLibrary(string root)
{
    public static PresetLibrary Default { get; } = new(Path.Combine(Documents(), "Freddie Data"));
    public string Root { get; } = Path.GetFullPath(root);
    public string SettingsPath => Path.Combine(Root, "settings.json");
    public FactoryPresets Factory { get; } = new(root);
    public string User => Path.Combine(Root, "User");
    public string IRs => Path.Combine(Root, "IRs");

    public static void WriteDefaults(string path) => WriteJson(path, new Settings(), overwrite: false);

    static string Documents()
    {
        var path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify);
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return path.Length == 0 || path == home ? Path.Combine(home, "Documents") : path;
    }

    public void Initialize()
    {
        Directory.CreateDirectory(User);
        Directory.CreateDirectory(Path.Combine(IRs, "User"));
        Factory.Initialize();
        if (!File.Exists(SettingsPath)) WriteJson(SettingsPath, new AppSettings
            { Audio = AudioDefaults.LegacyAudio(), PresetSource = PresetSource.Factory }, false);
    }

    public AppSettings Read() => PresetJson.Session(File.ReadAllText(SettingsPath))
        .MapCabinets(ir => Resolve(SettingsPath, ir));

    public static AudioConfig WorkerAudio()
    {
        try { if (File.Exists(Default.SettingsPath)) return AudioDefaults.ForPlatform(Default.Read().Audio); }
        catch (Exception e) when (IsFileError(e)) { }
        return AudioDefaults.ForPlatform(AudioDefaults.LegacyAudio());
    }

    public static bool IsFileError(Exception e) =>
        e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    // Keep paths inside the library portable when copying the whole folder.
    string? StoredPath(string file, string? ir)
    {
        if (ir == null) return null;
        if (BundledCabinets.Identifier(ir) is { } id) return id;
        string relative = Path.GetRelativePath(Root, ir);
        if (Path.IsPathRooted(relative) || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return ir;
        return Path.GetRelativePath(Path.GetDirectoryName(Path.GetFullPath(file))!, ir).Replace(Path.DirectorySeparatorChar, '/');
    }

    static string? Resolve(string file, string? ir) => ir == null ? null :
        BundledCabinets.Resolve(ir, Path.GetDirectoryName(Path.GetFullPath(file))!);

    public void Save(AppSettings state)
    {
        state.Validate();
        WriteJson(SettingsPath, state.MapCabinets(ir => StoredPath(SettingsPath, ir)));
    }

    public static bool SamePath(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
            OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    public void SaveTone(string path, Settings sound, string? ir)
    {
        if (SamePath(path, SettingsPath))
            throw new IOException(Locale.Get("settings.reservedName"));
        sound.Validate();
        WriteJson(path, new SavedTone(sound, StoredPath(path, ir)));
    }

    public static SavedTone ReadTone(string path, string? currentIR = null) => ReadDocument(path, currentIR).Tone;

    public static ToneDocument ReadDocument(string path, string? currentIR = null, CabDesign currentDesigner = default) =>
        PresetJson.Tone(File.ReadAllText(path), currentIR, ir => Resolve(path, ir), currentDesigner);

    internal static void WriteJson<T>(string path, T value, bool overwrite = true)
    {
        string temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temp, PresetJson.Serialize(value));
            File.Move(temp, path, overwrite);
        }
        finally { File.Delete(temp); }
    }
}
