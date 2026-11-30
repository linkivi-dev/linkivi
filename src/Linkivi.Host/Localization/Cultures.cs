using System.Globalization;

namespace Linkivi.Host.Localization;

/// <summary>
/// Interface languages. The person's choice is kept in a cookie; without it, the browser's
/// language is used, and English when the browser asks for a language Linkivi does not have.
/// </summary>
public static class Cultures
{
    public const string Default = "en";

    public static IReadOnlyList<string> Supported { get; } = ["en", "fr"];

    public static bool IsSupported(string? culture) =>
        culture is not null && Supported.Contains(culture, StringComparer.OrdinalIgnoreCase);

    public static RequestLocalizationOptions RequestLocalizationOptions()
    {
        var cultures = Supported.Select(name => new CultureInfo(name)).ToList();
        return new RequestLocalizationOptions
        {
            DefaultRequestCulture = new(Default),
            SupportedCultures = cultures,
            SupportedUICultures = cultures,
        };
    }
}
