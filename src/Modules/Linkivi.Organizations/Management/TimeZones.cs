using System.Globalization;

namespace Linkivi.Organizations.Management;

/// <summary>The time zones offered in the settings, by their IANA name (« Europe/Zurich »).</summary>
internal static class TimeZones
{
    private static readonly Lazy<IReadOnlyList<(string Id, string Label)>> Known = new(Load);

    /// <summary>Given to an organization whose browser sent no known zone.</summary>
    public const string Utc = "UTC";

    public static IReadOnlyList<(string Id, string Label)> All => Known.Value;

    public static bool IsKnown(string? id) => id is not null && All.Any(z => z.Id == id);

    private static List<(string Id, string Label)> Load() =>
        TimeZoneInfo.GetSystemTimeZones()
            .Select(zone => (Id: IanaId(zone), zone.BaseUtcOffset))
            .Append((Id: (string?)Utc, BaseUtcOffset: TimeSpan.Zero))
            .Where(zone => zone.Id is not null)
            .DistinctBy(zone => zone.Id)
            .OrderBy(zone => zone.BaseUtcOffset).ThenBy(zone => zone.Id, StringComparer.Ordinal)
            .Select(zone => (zone.Id!, $"{zone.Id} (UTC{Offset(zone.BaseUtcOffset)})"))
            .ToList();

    private static string? IanaId(TimeZoneInfo zone) =>
        zone.HasIanaId ? zone.Id
        : TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) ? iana
        : null;

    private static string Offset(TimeSpan offset) =>
        (offset < TimeSpan.Zero ? "−" : "+") + offset.Duration().ToString(@"hh\:mm", CultureInfo.InvariantCulture);
}
