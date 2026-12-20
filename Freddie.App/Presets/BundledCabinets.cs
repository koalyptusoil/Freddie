using Freddie.Localization;

namespace Freddie.App;

// Cabinet identifiers stay the same when the executable moves or a preset
// travels to a different OS. Only resolve them on the control thread.
static class BundledCabinets
{
    const string Prefix = "bundled:";
    public static readonly string Root = Path.Combine(AppContext.BaseDirectory, "IRs");
    public static readonly string Bass = Path.Combine(Root, "Bass Cabinets");
    public static readonly string Factory = Path.Combine(Root, "Factory");

    public static string? Identifier(string path)
    {
        string name = Path.GetRelativePath(Root, path).Replace(Path.DirectorySeparatorChar, '/');
        return Path.IsPathRooted(name) || name.StartsWith("../", StringComparison.Ordinal) || name == ".."
            ? null : Prefix + name;
    }

    static string FromName(string name)
    {
        if (!name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || name.Contains(':') ||
            name.Split('/').Any(part => part is "" or "." or ".."))
            throw new InvalidDataException(Locale.Get("settings.invalidCabinet"));
        return Path.Combine(Root, name.Replace('/', Path.DirectorySeparatorChar));
    }

    public static string Resolve(string ir, string directory)
    {
        string portable = ir.Replace('\\', '/');
        if (portable.StartsWith(Prefix, StringComparison.Ordinal))
            return FromName(portable[Prefix.Length..]);

        // Keep personal imports and any edited copies in the old location.
        string local = Path.GetFullPath(ir, directory);
        if (File.Exists(local)) return local;

        // Pre-bundle presets used relative paths, or absolute paths when
        // saved outside the library. Also recognize the other OS's separator.
        const string legacy = "/IRs/User/Bass Cabinets/";
        string path = "/" + portable;
        int start = path.LastIndexOf(legacy, StringComparison.OrdinalIgnoreCase);
        string? name = start >= 0 ? "Bass Cabinets/" + path[(start + legacy.Length)..] :
            path.EndsWith("/IRs/Factory/Studio 4x10.wav", StringComparison.OrdinalIgnoreCase)
                ? "Factory/Studio 4x10.wav" : null;
        if (name == null) return local;
        string replacement = FromName(name);
        return File.Exists(replacement) ? replacement : local;
    }
}
