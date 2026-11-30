using System.Globalization;

namespace Linkivi.Organizations.Management;

/// <summary>The time zones offered in the settings, by their IANA name (« Europe/Zurich »).</summary>
internal static class TimeZones
{
    private static readonly Lazy<IReadOnlyList<(string Id, string Label)>> Known = new(Load);

    /// <summary>Given to an organization whose browser sent no known zone.</summary>
    public const string Utc = "UTC";

    public static IReadOnlyList<(string Id, string Label)> All => Known.Value;

    /// <summary>
    /// An IANA name this server knows. Windows only lists one IANA name per Windows zone
    /// (« Europe/Berlin » for Zurich), so other IANA names are accepted too.
    /// </summary>
    public static bool IsKnown(string? id) =>
        id is not null && (All.Any(z => z.Id == id) || (id.Contains('/', StringComparison.Ordinal) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out _)));

    /// <summary>« Europe/Zurich (UTC+01:00) », for a zone that the list may not hold.</summary>
    public static string Label(string id) =>
        All.FirstOrDefault(z => z.Id == id).Label
        ?? (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? $"{id} (UTC{Offset(zone.BaseUtcOffset)})" : id);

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
