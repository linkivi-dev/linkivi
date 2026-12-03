using Linkivi.Playlists.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages;

/// <summary>
/// The « Filtres » panel of Écrans (ecrans.md, rule 8): the groups of choices, and the screens they keep. Sorted by zone
/// then name, they stay in their zones; by name or by last contact, they make one list.
/// </summary>
internal static class ScreenFilters
{
    private static readonly string[] Keys = [FilterQuery.SearchKey, "state", "zone", "format", "playlist", FilterQuery.SortKey];

    public static FilterQuery Query(string uri) => FilterQuery.Read("/screens", uri, Keys);

    public static bool Flat(FilterQuery query) => query[FilterQuery.SortKey] is "name" or "contact";

    public static IReadOnlyList<ZoneGroup> Apply(ScreenListing listing, FilterQuery query)
    {
        ArgumentNullException.ThrowIfNull(listing);
        ArgumentNullException.ThrowIfNull(query);
        var zone = Guid.TryParse(query["zone"], out var wanted) ? wanted : (Guid?)null;
        var groups = listing.Groups.Where(g => zone is null || g.Zone.Id == zone)
            .Select(g => g with { Screens = g.Screens.Where(s => Keeps(s, query)).ToList() })
            .Where(g => g.Screens.Count > 0)
            .ToList();
        if (!Flat(query) || groups.Count == 0)
        {
            return groups;
        }

        var screens = groups.SelectMany(g => g.Screens);
        var sorted = query[FilterQuery.SortKey] == "contact"
            ? screens.OrderByDescending(s => s.Device.LastSeenAt ?? DateTimeOffset.MinValue).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            : screens.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase);
        return [new ZoneGroup(groups[0].Zone, sorted.ToList())];
    }

    /// <summary>A playlist chosen from its usage bubble (listes.md, rule 17) shows as a chip of the Playlist group, with its name.</summary>
    public static IReadOnlyList<FilterGroup> Groups(
        FilterQuery query, IReadOnlyList<ZoneSummary> zones, IReadOnlyList<PlaylistSummary> playlists, IStringLocalizer<ScreenText> t)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(playlists);
        ArgumentNullException.ThrowIfNull(t);
        var chosen = Guid.TryParse(query["playlist"], out var id) ? playlists.FirstOrDefault(p => p.Id == id) : null;
        return
        [
            new(t["GroupState"], [query.Option("state", "online", t["StateOnline"]), query.Option("state", "offline", t["StateOffline"]), query.Option("state", "asleep", t["StateAsleep"]),
                query.Option("state", "never", t["StateNever"]), query.Option("state", "pending", t["StatePending"])]),
            new(t["GroupZone"], zones.Count > 1 ? zones.Select(z => query.Option("zone", z.Id.ToString(), z.Name)).ToList() : []),
            new(t["GroupFormat"], [query.Option("format", "landscape", t["FormatLandscape"]), query.Option("format", "portrait", t["FormatPortrait"])]),
            new(t["GroupPlaylist"], [query.Option("playlist", "yes", t["WithPlaylist"]), query.Option("playlist", "no", t["WithoutPlaylist"]),
                .. chosen is null ? Array.Empty<FilterOption>() : [query.Option("playlist", chosen.Id.ToString(), chosen.Name)]]),
            FilterGroup.Sorting(query.Sort(null, t["SortZone"]), query.Sort("name", t["SortName"]), query.Sort("contact", t["SortContact"])),
        ];
    }

    private static bool Keeps(ScreenRow screen, FilterQuery query) =>
        (query.Search is not { } search || screen.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
        && (query["state"] switch
        {
            "online" => screen.State is not ScreenState.Offline and not ScreenState.Asleep,
            "asleep" => screen.State == ScreenState.Asleep,
            "offline" => screen.State == ScreenState.Offline && screen.Device.LastSeenAt is not null,
            "never" => screen.Device.LastSeenAt is null,
            "pending" => screen.IsPending || screen.ScheduledAt is not null,
            _ => true,
        })
        && (query["format"] switch
        {
            "landscape" => !screen.Shape.IsPortrait,
            "portrait" => screen.Shape.IsPortrait,
            _ => true,
        })
        && (query["playlist"] switch
        {
            "yes" => screen.PlaylistName is not null,
            "no" => screen.PlaylistName is null,
            var id when Guid.TryParse(id, out var playlist) => screen.PlaylistIds.Contains(playlist),
            _ => true,
        });
}
