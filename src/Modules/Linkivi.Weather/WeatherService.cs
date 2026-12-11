using Linkivi.Weather.Contracts;

namespace Linkivi.Weather;

/// <summary>The weather (applications.md, rules 64 to 70; ADR 0030): forecasts per point, places by name, both kept in memory.</summary>
internal sealed class WeatherService(WeatherCache cache, IWeatherSource source, IPlaceSource places, TimeProvider clock) : IWeather
{
    public const int MaxQueryLength = 80;

    public const int MaxPlaces = 5;

    /// <summary>A forecast is read again after the source's « Expires », but not before 10 minutes nor after 2 hours.</summary>
    public static readonly TimeSpan Soonest = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan Latest = TimeSpan.FromHours(2);

    /// <summary>After a failure, the source is asked again this much later.</summary>
    public static readonly TimeSpan AfterFailure = TimeSpan.FromMinutes(10);

    public async Task<PlaceSearch> SearchAsync(string? query, string language, CancellationToken cancellationToken = default)
    {
        var name = string.Join(' ', (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (name.Length is 0 or > MaxQueryLength)
        {
            return new PlaceSearch(PlaceSearchStatus.Invalid, []);
        }

        var lang = language is "en" ? "en" : "fr";
        var key = $"{lang}:{name.ToLowerInvariant()}";
        if (cache.Found(key, clock.GetUtcNow()) is { } kept)
        {
            return Result(kept);
        }

        await cache.Searching.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (cache.Found(key, clock.GetUtcNow()) is { } again)
            {
                return Result(again);
            }

            if (cache.SearchedAt is { } last && clock.GetUtcNow() - last < TimeSpan.FromSeconds(1))
            {
                await Task.Delay(TimeSpan.FromSeconds(1) - (clock.GetUtcNow() - last), clock, cancellationToken).ConfigureAwait(false);
            }

            cache.SearchedAt = clock.GetUtcNow();
            var found = await places.SearchAsync(name, lang, cancellationToken).ConfigureAwait(false);
            if (found is null)
            {
                return new PlaceSearch(PlaceSearchStatus.Unreachable, []);
            }

            var usable = found.Where(p => p.IsUsable).Select(Rounded).DistinctBy(p => (p.Name, p.Region)).Take(MaxPlaces).ToList();
            cache.Keep(key, usable, clock.GetUtcNow());
            return Result(usable);
        }
        finally
        {
            cache.Searching.Release();
        }
    }

    public IReadOnlyDictionary<string, DateTimeOffset> Failing(IEnumerable<string> keys) =>
        keys.Distinct().Select(k => (Key: k, Since: cache.Peek(k)?.FailingSince)).Where(p => p.Since is not null).ToDictionary(p => p.Key, p => p.Since!.Value);

    public async Task<WeatherForecast?> ForecastAsync(double latitude, double longitude, TimeZoneInfo zone, CancellationToken cancellationToken = default)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180 || double.IsNaN(latitude) || double.IsNaN(longitude))
        {
            return null;
        }

        var (lat, lon) = (WeatherPoint.Round(latitude), WeatherPoint.Round(longitude));
        var entry = cache.Point(WeatherPoint.KeyOf(lat, lon), clock.GetUtcNow());
        if (IsDue(entry))
        {
            await entry.Reading.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (IsDue(entry))
                {
                    await ReadAsync(entry, lat, lon, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                entry.Reading.Release();
            }
        }

        var now = clock.GetUtcNow();
        return entry.ReadAt is not { } readAt || entry.Hours.Count == 0
            ? null
            : new WeatherForecast(entry.Hours.Where(h => now - h.At < TimeSpan.FromHours(6)).ToList(), WeatherDays.Of(entry.Hours, zone, now), readAt, entry.FailingSince);
    }

    private async Task ReadAsync(PointEntry entry, double latitude, double longitude, CancellationToken cancellationToken)
    {
        var reading = await source.ReadAsync(latitude, longitude, entry.Hours.Count > 0 ? entry.LastModified : null, cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        if (reading is null)
        {
            entry.FailingSince ??= now;
            entry.ReadAgainAt = now + AfterFailure;
            return;
        }

        var expires = reading.Expires is { } at ? at - now : TimeSpan.FromMinutes(30);
        entry.ReadAgainAt = now + (expires < Soonest ? Soonest : expires > Latest ? Latest : expires);
        entry.FailingSince = null;
        entry.ReadAt = now;
        if (reading.NotModified)
        {
            return;
        }

        var first = reading.Hours.Count > 0 ? reading.Hours[0].At : now;
        entry.Hours = entry.Hours.Where(h => h.At < first && now - h.At < TimeSpan.FromDays(1)).Concat(reading.Hours).ToList();
        entry.LastModified = reading.LastModified;
    }

    private bool IsDue(PointEntry entry) => entry.ReadAgainAt is not { } at || clock.GetUtcNow() >= at;

    private static PlaceSearch Result(IReadOnlyList<WeatherPlace> found) =>
        new(found.Count == 0 ? PlaceSearchStatus.NotFound : PlaceSearchStatus.Found, found);

    /// <summary>MET Norway takes 4 decimals at most.</summary>
    private static WeatherPlace Rounded(WeatherPlace place) =>
        place with { Name = place.Name.Trim(), Region = place.Region.Trim(), Latitude = Math.Round(place.Latitude, 4), Longitude = Math.Round(place.Longitude, 4) };
}
