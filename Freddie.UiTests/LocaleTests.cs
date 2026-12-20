using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Freddie.App;
using Freddie.Dsp;
using Freddie.Localization;
using static TestAssert;

static class LocaleTests
{
    public static void Run([CallerFilePath] string source = "")
    {
        string root = Directory.CreateTempSubdirectory("freddie-locales-").FullName;
        try
        {
            var system = CultureInfo.GetCultureInfo("fr-CA");
            Catalog Load(string? language = null) => Catalog.Load(root, language, system);

            var english = Load();
            Check(english["action.apply"].Text == "Apply" && english["tuner.hz"].Format?.MinimumArgumentCount == 1,
                "embedded English works with no locale files");

            File.WriteAllText(Path.Combine(root, "en.json"), """{"rack.live":"PLAY"}""");
            File.WriteAllText(Path.Combine(root, "fr.json"), """
                {
                  "action.apply": "Appliquer", "view.tuner": "Accordeur",
                  "audio.samples": "{0} échantillons", "midi.description": "CC {1} sur canal {0}"
                }
                """);
            File.WriteAllText(Path.Combine(root, "fr-CA.json"), """
                {
                  "action.apply": "Confirmer", "view.tuner": null, "dial.gain": "   ",
                  "audio.samples": "{1}", "eq.band": "{1}", "status.latency": "{0:Q}",
                  "tuner.hz": "{0", "hint.tab": "{1} {1}", "unknown": 0
                }
                """);
            var regional = Load();
            Check(regional["action.apply"].Text == "Confirmer" && regional["view.tuner"].Text == "Accordeur" &&
                  regional["rack.live"].Text == "PLAY" && regional["dial.gain"].Text == "GAIN",
                "regional, parent, external and embedded English fallback is per key");
            Check(string.Format(null, regional["midi.description"].Format!, 2, 64) == "CC 64 sur canal 2" &&
                  regional["audio.samples"].Text == "{0} échantillons",
                "UTF-8 and reordered arguments work while invalid regional placeholders keep the parent format");
            Check(new[] { "eq.band", "status.latency", "tuner.hz", "hint.tab" }.All(k =>
                  regional[k].Text == english[k].Text), "missing, changed, unbalanced and repeated format slots fall back");
            Check(Load("fr")["action.apply"].Text == "Appliquer" && Load("en-US")["action.apply"].Text == "Apply" &&
                  Load("../bad")["action.apply"].Text == "Confirmer", "language override uses culture names, never paths");

            File.WriteAllText(Path.Combine(root, "fr-CA.json"), "[");
            File.WriteAllText(Path.Combine(root, "en.json"), "null");
            var recovered = Load();
            Check(recovered["action.apply"].Text == "Appliquer" && recovered["rack.live"].Text == "START" &&
                  regional["action.apply"].Text == "Confirmer", "broken files are optional and a running catalog stays stable");

            File.WriteAllText(Path.Combine(root, "fr.json"), """{"view.tuner":"\uDC00", "action.apply":"OK"}""");
            var damaged = Load("fr");
            Check(damaged["view.tuner"].Text == "Tuner" && damaged["action.apply"].Text == "OK",
                "bad Unicode in one translation does not prevent startup or hide other entries");

            // The CLI and saved settings refer to the original factory names.
            Check(FactoryPresets.Originals.Select((p, i) => FactoryLabels.Preset(i) == p.Name).All(match => match) &&
                  BassTuning.Tunings.All(t => FactoryLabels.Tuning(t) == t.Name),
                "English display labels match every factory preset and tuning in order");
            var custom = new BassTuning("À ma façon", 24, 29, 34, 39);
            Check(FactoryLabels.Tuning(custom) == custom.Name && ViewTab.All.All(tab => tab.HitKey != tab.Label),
                "custom names and tab interactions remain independent of translated labels");

            if (File.Exists(source)) CheckUsage(Directory.GetParent(source)!.Parent!.FullName, english);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    // Include rarely triggered driver errors and non-interactive command paths.
    static void CheckUsage(string repository, Catalog english)
    {
        var calls = new Regex(@"Locale\.(Get|Format)\(""([^""]+)""");
        var keys = new HashSet<string>();
        foreach (string project in new[] { "Freddie.App", "Freddie.Audio", "Freddie.Dsp" })
            foreach (string file in Directory.EnumerateFiles(Path.Combine(repository, project), "*.cs", SearchOption.AllDirectories))
                foreach (Match match in calls.Matches(File.ReadAllText(file)))
                {
                    var key = match.Groups[2].Value;
                    var message = english[key];
                    if (string.IsNullOrWhiteSpace(message.Text) || (message.Format != null) != (match.Groups[1].Value == "Format"))
                        throw new InvalidDataException($"Check locale entry {key} used in {file}");
                    keys.Add(key);
                }

        var filePath = Path.Combine(AppContext.BaseDirectory, "Locales", "en.json");
        using var json = JsonDocument.Parse(File.ReadAllBytes(filePath));
        foreach (var entry in json.RootElement.EnumerateObject())
            if (!keys.Remove(entry.Name) || entry.Value.GetString() != english[entry.Name].Text)
                throw new InvalidDataException($"Unused, duplicate or stale locale entry {entry.Name}");
        Check(keys.Count == 0, "every message is referenced, has the correct format and ships with the app");
    }
}
