using System.Globalization;
using Linkivi.Integrations.Console;
using Microsoft.Extensions.Localization;

namespace Linkivi.Integrations.Pages;

/// <summary>How the console says a provider's state, dates and journal (maquette console-integrations.html, frames 1, 2 and 4).</summary>
internal static class ProviderWords
{
    /// <summary>The team's days are those of Zurich, like the clients created in the console.</summary>
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    public static string Tag(ProviderState state) => state switch
    {
        ProviderState.Plugged => "tag tag-ok",
        ProviderState.Refused => "tag tag-off",
        ProviderState.Server => "tag tag-sync",
        _ => "tag",
    };

    public static string Hour(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Zone).ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Day(DateTimeOffset at, IStringLocalizer t) =>
        TimeZoneInfo.ConvertTime(at, Zone).ToString(t["DayFormat"], CultureInfo.CurrentCulture);

    /// <summary>The line under the state: since when, how many companies use it, the last refusal, or the server's variables.</summary>
    public static string? Note(ProviderLine line, IStringLocalizer t)
    {
        var companies = line.Provider.Applications.Count == 0 ? null : line.Companies == 1 ? t["CompaniesOne"].Value : t["CompaniesMany", line.Companies].Value;
        return line.State switch
        {
            ProviderState.Plugged when line.Row?.PluggedAt is { } since => Join(t["Since", Day(since, t)], companies),
            ProviderState.Refused when line.Row?.CheckedAt is { } at => t["LastTry", Day(at, t)],
            ProviderState.Server => Join(Integrations.ServerSettings.Variables(line.Provider.Key), companies),
            _ => null,
        };
    }

    public static string Action(ProviderState state) => state switch
    {
        ProviderState.NotPlugged => "Plug",
        ProviderState.Refused => "Fix",
        _ => "Settings",
    };

    private static string Join(string first, string? second) => second is null ? first : $"{first} · {second}";
}
