using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// The numbered JSON originals define the menu order and provide clean copies
// for first launch and reset. Only read the editable copies on preset recall.
sealed class FactoryPresets(string root)
{
    public string Folder { get; } = Path.Combine(Path.GetFullPath(root), "Presets");
    public static readonly IReadOnlyList<(string Name, Settings Sound)> Originals = LoadOriginals();

    static (string Name, Settings Sound)[] LoadOriginals()
    {
        const string prefix = "Freddie.Presets.";
        var assembly = typeof(FactoryPresets).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(key =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(key)!);
                var original = PresetJson.Tone(reader.ReadToEnd(), null, ir => ir);
                string file = Path.GetFileNameWithoutExtension(key[prefix.Length..]);
                return (file[(file.IndexOf(' ') + 1)..], original.Tone.Sound);
            }).ToArray();
    }

    public static int IndexOf(string name)
    {
        for (int i = 0; i < Originals.Count; i++)
            if (Originals[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    public string FilePath(int index) => Path.Combine(Folder, Originals[index].Name + ".json");

    // Only canonical files can be reset. A personal copy can share a factory name.
    public int IndexOfFile(string path)
    {
        int index = IndexOf(Path.GetFileNameWithoutExtension(path));
        return index >= 0 && PresetLibrary.SamePath(path, FilePath(index)) ? index : -1;
    }

    public void Initialize()
    {
        for (int i = 0; i < Originals.Count; i++) EnsureFile(i);
    }

    string EnsureFile(int index)
    {
        string path = FilePath(index);
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Folder);
            try { PresetLibrary.WriteJson(path, Originals[index].Sound, overwrite: false); }
            catch (IOException) when (File.Exists(path)) { } // Another instance created it first.
        }
        return path;
    }

    // Original flat presets inherit the working cabinet. Files written through
    // Save preset include their own IR and designer settings.
    public ToneDocument Read(int index, string? currentIR = null, CabDesign currentDesigner = default) =>
        PresetLibrary.ReadDocument(EnsureFile(index), currentIR, currentDesigner);

    public ToneDocument Read(string name)
    {
        int index = IndexOf(name);
        if (index < 0) throw new ArgumentException(Locale.Format("cli.unknownPreset", name));
        return Read(index);
    }

    public void Reset(int index)
    {
        Directory.CreateDirectory(Folder);
        PresetLibrary.WriteJson(FilePath(index), Originals[index].Sound);
    }
}
