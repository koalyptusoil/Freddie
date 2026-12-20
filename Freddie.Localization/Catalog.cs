using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Freddie.Localization;

internal sealed class Catalog
{
    internal readonly record struct Message(string Text, CompositeFormat? Format);

    readonly FrozenDictionary<string, Message> messages;
    public Message this[string key] => messages[key];

    Catalog(Dictionary<string, string> translations)
    {
        messages = translations.ToFrozenDictionary(pair => pair.Key, pair =>
            new Message(pair.Value, pair.Value.Contains('{') ? CompositeFormat.Parse(pair.Value) : null),
            StringComparer.Ordinal);
    }

    public static Catalog Load(string directory, string? requested, CultureInfo system)
    {
        using var stream = typeof(Catalog).Assembly.GetManifestResourceStream("Freddie.Locales.en.json")!;
        var english = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        var translations = new Dictionary<string, string>(english, StringComparer.Ordinal);
        foreach (var name in Languages(requested, system))
        {
            var path = Path.Combine(directory, name + ".json");
            if (!File.Exists(path)) continue;
            try
            {
                using var file = File.OpenRead(path);
                using var document = JsonDocument.Parse(file);
                if (document.RootElement.ValueKind != JsonValueKind.Object) continue;
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (Read(property) is not { } entry || !english.TryGetValue(entry.Key, out var original)) continue;
                    if (entry.Text == original || ValidFormat(original, entry.Text))
                        translations[entry.Key] = entry.Text;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                // An optional file must never prevent launching Freddie or its audio worker.
            }
        }
        return new Catalog(translations);
    }

    // Apply broad translations first, so a regional file need only contain differences.
    static IEnumerable<string> Languages(string? requested, CultureInfo system)
    {
        var culture = system;
        if (!string.IsNullOrWhiteSpace(requested))
        {
            try { culture = CultureInfo.GetCultureInfo(requested); }
            catch (CultureNotFoundException) { culture = system; }
        }
        var languages = new Stack<string>();
        for (; culture.Name.Length > 0; culture = culture.Parent)
            if (culture.Name != "en" && culture.Name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
                languages.Push(culture.Name);
        languages.Push("en");
        return languages;
    }

    // JsonDocument validates Unicode when strings are read. Skip just the damaged entry.
    static (string Key, string Text)? Read(JsonProperty property)
    {
        if (property.Value.ValueKind != JsonValueKind.String) return null;
        try
        {
            var text = property.Value.GetString();
            return string.IsNullOrWhiteSpace(text) ? null : (property.Name, text);
        }
        catch (InvalidOperationException) { return null; }
    }

    // A translation may reorder arguments but must keep their types, widths and precision.
    static bool ValidFormat(string original, string translation)
    {
        if (!original.Contains('{')) return !translation.Contains('{') && !translation.Contains('}');
        if (translation.Contains("{{") || translation.Contains("}}")) return false;
        static IEnumerable<string> Slots(string text) =>
            Regex.Matches(text, @"\{[^{}]+\}").Select(m => m.Value).Order(StringComparer.Ordinal);
        try
        {
            _ = CompositeFormat.Parse(translation);
            return Slots(original).SequenceEqual(Slots(translation));
        }
        catch (FormatException) { return false; }
    }
}
