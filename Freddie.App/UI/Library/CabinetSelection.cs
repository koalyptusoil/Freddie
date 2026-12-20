using Freddie.Dsp;
using Freddie.Localization;

namespace Freddie.App;

// Only the label reaches the rack. Impulse samples stay in the audio and
// patch paths, and no directory is enumerated during a meter repaint.
readonly record struct CabinetLabel(string Name, string Source)
{
    public static CabinetLabel Studio => new(Locale.Get("cabinet.studio"), Locale.Get("cabinet.builtIn"));

    public static CabinetLabel From(string? path, CabDesign design)
    {
        if (design.Enabled)
        {
            var first = DesignerLayout.MicName(design.A.Mic);
            string mics = design.Dual
                ? Locale.Format("cabinet.micPair", first, DesignerLayout.MicName(design.B.Mic))
                : first;
            return new(DesignerLayout.BoxName(design.Box), Locale.Format("cabinet.designed", mics));
        }
        if (path == null) return Studio;
        var folder = Path.GetDirectoryName(path)!;
        string source = BundledCabinets.Identifier(path) == null
            ? Path.GetFileName(folder)
            : Path.GetRelativePath(BundledCabinets.Root, folder);
        if (source is "" or ".") source = Locale.Get("library.impulses");
        return new(Path.GetFileNameWithoutExtension(path), source.Replace(Path.DirectorySeparatorChar.ToString(), "  /  "));
    }
}

sealed partial class AmpWindow
{
    string? lastLabelPath;

    CabinetLabel CurrentCabinetLabel()
    {
        if (rendered != null && rendered.Sound.Designer == sound.Designer && irPath == lastLabelPath)
            return rendered.Cabinet;
        lastLabelPath = irPath;
        return CabinetLabel.From(irPath, sound.Designer);
    }

    static readonly SpeakerBox[] Boxes = Enum.GetValues<SpeakerBox>();

    void StepCabinet(int direction)
    {
        if (sound.Designer.Enabled)
        {
            int index = Array.IndexOf(Boxes, sound.Designer.Box);
            ChooseBox(Boxes[(index + direction + Boxes.Length) % Boxes.Length]);
            return;
        }

        // Only traverse the installed packs. For arbitrary imports, audition
        // siblings without walking the user's entire directory tree.
        bool bundled = irPath == null || BundledCabinets.Identifier(irPath) != null;
        string folder = bundled ? BundledCabinets.Root : Path.GetDirectoryName(irPath!)!;
        var files = CabinetFiles(folder, bundled).ToArray();
        if (files.Length == 0) return;
        // Treat the factory copy of Studio as the built-in stop so the
        // first press from the default tone auditions a different sound.
        string studio = Path.Combine(BundledCabinets.Factory, "Studio 4x10.wav");
        int current = Array.FindIndex(files, path => PresetLibrary.SamePath(path, irPath ?? studio));
        int next = current < 0 ? (direction > 0 ? 0 : files.Length - 1)
            : (current + direction + files.Length) % files.Length;
        if (next == current) return;
        LoadCabinet(files[next] == studio ? null : files[next]);
    }

    // Use the same folder ordering and WAV filter as the dropdown. Ignore
    // directory links when stepping recursively to avoid loops.
    static IEnumerable<string> CabinetFiles(string directory, bool recursive)
    {
        foreach (var entry in LibraryEntries(directory))
        {
            if (entry is DirectoryInfo)
            {
                if (recursive && !entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    foreach (string path in CabinetFiles(entry.FullName, true)) yield return path;
            }
            else if (IsWave(entry)) yield return entry.FullName;
        }
    }
}
