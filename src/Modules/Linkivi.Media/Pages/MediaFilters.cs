using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Media.Pages;

/// <summary>The « Filtres » panel of Médias (medias.md, rule 6): what the address asks for, and the groups of choices.</summary>
internal static class MediaFilters
{
    private static readonly string[] Keys = [FilterQuery.SearchKey, "type", "state", "use", "format", "added", FilterQuery.SortKey, FilterQuery.FolderKey];

    public static FilterQuery Query(string uri) => FilterQuery.Read("/media", uri, Keys);

    public static MediaFilter Of(FilterQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return new MediaFilter(
            query.Search,
            query["type"] switch { "image" => MediaKind.Image, "video" => MediaKind.Video, _ => null },
            query["state"] switch { "ready" => MediaState.Ready, "converting" => MediaState.Converting, "failed" => MediaState.Failed, _ => null },
            query["use"] switch { "yes" => true, "no" => false, _ => null },
            query["format"] switch { "landscape" => MediaShape.Landscape, "portrait" => MediaShape.Portrait, "square" => MediaShape.Square, _ => null },
            FilterQuery.Number(query["added"]) is 7 or 30 ? FilterQuery.Number(query["added"]) : null,
            query[FilterQuery.SortKey] switch { "name" => MediaSort.Name, "size" => MediaSort.Size, _ => MediaSort.Recent });
    }

    public static IReadOnlyList<FilterGroup> Groups(FilterQuery query, IStringLocalizer<MediaText> t)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(t);
        return
        [
            new(t["GroupType"], [query.Option("type", "image", t["FilterImages"]), query.Option("type", "video", t["FilterVideos"])]),
            new(t["GroupState"], [query.Option("state", "ready", t["StateReady"]), query.Option("state", "converting", t["StateConverting"]), query.Option("state", "failed", t["StateFailed"])]),
            new(t["GroupUse"], [query.Option("use", "yes", t["UseYes"]), query.Option("use", "no", t["UseNo"])]),
            new(t["GroupFormat"], [query.Option("format", "landscape", t["FormatLandscape"]), query.Option("format", "portrait", t["FormatPortrait"]), query.Option("format", "square", t["FormatSquare"])]),
            new(t["GroupAdded"], [query.Option("added", "7", t["Added7"]), query.Option("added", "30", t["Added30"])]),
            FilterGroup.Sorting(query.Sort(null, t["SortRecent"]), query.Sort("name", t["SortName"]), query.Sort("size", t["SortSize"])),
        ];
    }
}
