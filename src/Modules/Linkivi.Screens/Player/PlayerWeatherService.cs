using Linkivi.Organizations.Contracts;
using Linkivi.Screens.Pages;
using Linkivi.Screens.Scenes;
using Linkivi.Screens.Widgets;
using Linkivi.Weather.Contracts;

namespace Linkivi.Screens.Player;

/// <summary>
/// The forecast of a place a screen shows (applications.md, rules 68 to 70; ADR 0030): only for a weather widget the screen, or one of its
/// scenes, got at « Publier ». The days are cut at the company's midnight.
/// </summary>
internal sealed class PlayerWeatherService(IWeather weather, IOrganizationDirectory organizations)
{
    public async Task<PlayerWeather?> ForecastAsync(Screen screen, string key, CancellationToken cancellationToken = default)
    {
        var url = WidgetRules.WeatherUrl(key);
        var shown = WidgetRules.Read(screen.PublishedWidgets).Concat(SceneRules.Read(screen.PublishedScenes).SelectMany(s => WidgetRules.Read(s.Widgets)));
        if (!shown.Any(w => w.Weather == url) || WeatherPoint.Parse(key) is not var (latitude, longitude))
        {
            return null;
        }

        var zone = ScreenFormat.Zone((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.TimeZone);
        return await weather.ForecastAsync(latitude, longitude, zone, cancellationToken).ConfigureAwait(false) is { } forecast
            ? new PlayerWeather(
                forecast.ReadAt,
                forecast.Hours.Select(h => new PlayerWeatherHour(h.At, h.Temperature, h.Sky, h.Night, h.Wind)).ToList(),
                forecast.Days.Select(d => new PlayerWeatherDay(d.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), d.Min, d.Max, d.Sky)).ToList())
            : null;
    }
}
