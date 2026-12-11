using Linkivi.Modularity;
using Linkivi.Weather.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Weather;

/// <summary>
/// « Rechercher » and the preview of the Météo widget in the back-office (applications.md, rules 65 and 66): only to a member of a company.
/// The browser never reaches MET Norway nor Nominatim.
/// </summary>
internal static class WeatherEndpoints
{
    public const string PlacesPath = "/weather/places";

    public const string ForecastPath = "/weather/forecast";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(PlacesPath, async (string? q, string? lang, ICurrentOrganization organization, IWeather weather, CancellationToken cancellationToken) =>
            organization.OrganizationId is null
                ? Results.NotFound()
                : Results.Ok(await weather.SearchAsync(q, lang ?? "fr", cancellationToken).ConfigureAwait(false)));
        endpoints.MapGet(ForecastPath, async (double? lat, double? lon, string? tz, ICurrentOrganization organization, IWeather weather, HttpContext http, CancellationToken cancellationToken) =>
        {
            if (organization.OrganizationId is null || lat is not { } latitude || lon is not { } longitude
                || await weather.ForecastAsync(latitude, longitude, Zone(tz), cancellationToken).ConfigureAwait(false) is not { } forecast)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "private, max-age=300";
            return Results.Ok(forecast);
        });
    }

    private static TimeZoneInfo Zone(string? id) => id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : TimeZoneInfo.Utc;
}
