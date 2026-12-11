using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The « Filtres » panel of Listes (listes.md, rule 5): the groups of choices, and the cards they keep, sorted.</summary>
internal static class PlaylistFilters
{
    private static readonly string[] Keys = [FilterQuery.SearchKey, "screens", "zone", "content", FilterQuery.SortKey, FilterQuery.FolderKey];

    public static FilterQuery Query(string uri) => FilterQuery.Read("/playlists", uri, Keys);

    public static IReadOnlyList<PlaylistCard> Apply(IReadOnlyList<PlaylistCard> cards, FilterQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        IEnumerable<PlaylistCard> kept = cards;
        if (query.Search is { } search)
        {
            kept = kept.Where(c => c.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        }

        kept = query["screens"] switch
        {
            "yes" => kept.Where(c => c.Screens > 0),
            "no" => kept.Where(c => c.Screens == 0),
            _ => kept,
        };
        if (Guid.TryParse(query["zone"], out var zone))
        {
            kept = kept.Where(c => c.Zones.Contains(zone));
        }

        kept = query["content"] switch
        {
            "videos" => kept.Where(c => c.HasVideo),
            "empty" => kept.Where(c => c.Contents == 0),
            _ => kept,
        };
        return (query[FilterQuery.SortKey] switch
        {
            "name" => kept.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase),
            "loop" => kept.OrderByDescending(c => c.LoopSeconds).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => kept.OrderByDescending(c => c.UpdatedAt),
        }).ToList();
    }

    public static IReadOnlyList<FilterGroup> Groups(FilterQuery query, IReadOnlyList<ZoneSummary> zones, IStringLocalizer<PlaylistText> t)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(t);
        return
        [
            new(t["GroupScreens"], [query.Option("screens", "yes", t["OnScreens"]), query.Option("screens", "no", t["OnNoScreen"])]),
            new(t["GroupZone"], zones.Count > 1 ? zones.Select(z => query.Option("zone", z.Id.ToString(), z.Name)).ToList() : []),
            new(t["GroupContent"], [query.Option("content", "videos", t["WithVideos"]), query.Option("content", "empty", t["Empty"])]),
            FilterGroup.Sorting(query.Sort(null, t["SortRecent"]), query.Sort("name", t["SortName"]), query.Sort("loop", t["SortLoop"])),
        ];
    }
}
