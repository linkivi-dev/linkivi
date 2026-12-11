using Linkivi.Weather.Contracts;

namespace Linkivi.Weather;

/// <summary>
/// Fixed places and forecasts instead of the web (« Weather:Source » = « Fake »), for the tests, the demo and local work without network
/// (ADR 0030). « Panne » finds nothing because the search does not answer; the point 0, 0 never gets a forecast.
/// </summary>
internal sealed class FakeWeatherSource(TimeProvider clock) : IWeatherSource, IPlaceSource
{
    public const string Down = "Panne";

    public static readonly IReadOnlyList<WeatherPlace> Known =
    [
        new("Lausanne", "Vaud, Suisse", 46.5218, 6.6327),
        new("Genève", "Genève, Suisse", 46.2018, 6.1466),
        new("Saint-Martin", "Valais, Suisse", 46.1857, 7.4449),
        new("Saint-Martin", "Fribourg, Suisse", 46.5765, 6.8656),
        new("Saint-Martin-d'Hères", "Auvergne-Rhône-Alpes, France", 45.1672, 5.7653),
        new("Zurich", "Zurich, Suisse", 47.3744, 8.5410),
    ];

    private static readonly string[] Skies = [Sky.Partly, Sky.Rain, Sky.Clear, Sky.Cloudy, Sky.Snow, Sky.Storm, Sky.Fog, Sky.Sleet];

    /// <summary>How many times a forecast was read, for the tests of the cache.</summary>
    public int Reads { get; private set; }

    public Task<IReadOnlyList<WeatherPlace>?> SearchAsync(string query, string language, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WeatherPlace>?>(string.Equals(query, Down, StringComparison.OrdinalIgnoreCase)
            ? null
            : Known.Where(p => p.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToList());

    /// <summary>From the current hour, 60 hours then every 6 hours to 9 days: 14 °C at noon, 8 °C less at night, a sky per day.</summary>
    public Task<WeatherReading?> ReadAsync(double latitude, double longitude, DateTimeOffset? lastModified, CancellationToken cancellationToken)
    {
        if (latitude == 0 && longitude == 0)
        {
            return Task.FromResult<WeatherReading?>(null);
        }

        Reads++;
        var now = clock.GetUtcNow();
        var start = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var hours = new List<WeatherHour>();
        for (var at = start; at < start.AddDays(9); at = at < start.AddHours(60) ? at.AddHours(1) : at.AddHours(6))
        {
            var day = (int)(at.Date - start.Date).TotalDays;
            var night = at.Hour is < 6 or >= 18;
            var temperature = 14 - day - (8 * Math.Abs(at.Hour - 12) / 12.0);
            hours.Add(new WeatherHour(at, Math.Round(temperature, 1), Skies[day % Skies.Length], night, 14, day % 2 == 1 ? 1.2 : 0, 70));
        }

        return Task.FromResult<WeatherReading?>(new WeatherReading(hours, now.AddMinutes(30), now));
    }
}
