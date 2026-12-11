using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The words under the name of a Météo content (applications.md, rule 74): presentation, °F, look, period.</summary>
internal static class WeatherBadges
{
    public static IReadOnlyList<string> Of(WeatherSettings weather, IStringLocalizer<PlaylistText> text)
    {
        var badges = new List<string> { text[weather.Presentation == WeatherSettings.Today ? "WeatherToday" : "WeatherDays"].Value };
        if (weather.Unit == WeatherSettings.Fahrenheit)
        {
            badges.Add("°F");
        }

        if (weather.Look != RssSettings.Dark)
        {
            badges.Add(text[weather.Look == RssSettings.Light ? "LookLight" : "LookColor"]);
        }

        if (ContentBadges.Period(weather.From, weather.To, text) is { } period)
        {
            badges.Add(period);
        }

        return badges;
    }
}
