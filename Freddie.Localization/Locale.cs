using System.Globalization;

namespace Freddie.Localization;

/// <summary>Process-wide display strings. The audio worker inherits the same language selection.</summary>
public static class Locale
{
    static readonly Catalog current;

    static Locale()
    {
        current = Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Locales"),
            Environment.GetEnvironmentVariable("FREDDIE_LOCALE"), CultureInfo.CurrentUICulture);
    }

    // Force all locale file access to finish before a stream can open.
    public static void Initialize() => _ = current;

    public static string Get(string key) => current[key].Text;

    // Reuse the parsed composite formats and avoid boxing numeric dial and meter values.
    public static string Format<T>(string key, T value) =>
        string.Format(CultureInfo.CurrentCulture, current[key].Format!, value);

    public static string Format<T1, T2>(string key, T1 first, T2 second) =>
        string.Format(CultureInfo.CurrentCulture, current[key].Format!, first, second);

    public static string Format<T1, T2, T3>(string key, T1 first, T2 second, T3 third) =>
        string.Format(CultureInfo.CurrentCulture, current[key].Format!, first, second, third);

    public static string Format(string key, params ReadOnlySpan<object?> values) =>
        string.Format(CultureInfo.CurrentCulture, current[key].Format!, values);
}
