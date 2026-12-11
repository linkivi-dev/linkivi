using System.Collections.Concurrent;
using Linkivi.Weather.Contracts;

namespace Linkivi.Weather;

/// <summary>
/// The forecasts read, in the server's memory, per point to 2 decimals (applications.md, rule 68; ADR 0030): the same for every company,
/// since the weather of a place is public. The places found, per name and language, for a day. A restart empties both.
/// </summary>
internal sealed class WeatherCache
{
    public const int MaxPoints = 5000;

    public const int MaxSearches = 2000;

    private readonly ConcurrentDictionary<string, PointEntry> points = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, IReadOnlyList<WeatherPlace> Places)> searches = new(StringComparer.Ordinal);

    /// <summary>One search at a time, and one per second, as Nominatim asks.</summary>
    public SemaphoreSlim Searching { get; } = new(1, 1);

    public DateTimeOffset? SearchedAt { get; set; }

    public PointEntry Point(string key, DateTimeOffset now)
    {
        var entry = points.GetOrAdd(key, _ => new PointEntry());
        entry.UsedAt = now;
        Trim(points, MaxPoints, e => e.UsedAt);
        return entry;
    }

    /// <summary>The point as it is, without counting it as used; null when it was never asked.</summary>
    public PointEntry? Peek(string key) => points.GetValueOrDefault(key);

    public IReadOnlyList<WeatherPlace>? Found(string query, DateTimeOffset now) =>
        searches.TryGetValue(query, out var found) && now - found.At < TimeSpan.FromDays(1) ? found.Places : null;

    public void Keep(string query, IReadOnlyList<WeatherPlace> places, DateTimeOffset now)
    {
        searches[query] = (now, places);
        Trim(searches, MaxSearches, e => e.At);
    }

    private static void Trim<T>(ConcurrentDictionary<string, T> entries, int most, Func<T, DateTimeOffset> usedAt)
    {
        if (entries.Count <= most)
        {
            return;
        }

        foreach (var old in entries.OrderBy(e => usedAt(e.Value)).Take(entries.Count - most).ToList())
        {
            entries.TryRemove(old.Key, out _);
        }
    }
}

internal sealed class PointEntry
{
    public SemaphoreSlim Reading { get; } = new(1, 1);

    public DateTimeOffset UsedAt { get; set; }

    /// <summary>Not read again before this time (the source's « Expires », within bounds), even after a failure.</summary>
    public DateTimeOffset? ReadAgainAt { get; set; }

    public DateTimeOffset? LastModified { get; set; }

    public DateTimeOffset? ReadAt { get; set; }

    /// <summary>The last hours the source gave, with those of the last day already past, for the lowest temperature of today.</summary>
    public IReadOnlyList<WeatherHour> Hours { get; set; } = [];

    public DateTimeOffset? FailingSince { get; set; }
}
