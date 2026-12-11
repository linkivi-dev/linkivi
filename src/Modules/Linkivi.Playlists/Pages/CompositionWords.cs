using System.Globalization;
using Linkivi.Playlists.Compositions;
using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The words of a composition card (compositions.md, rule 1 bis), and the filters of the Compositions page.</summary>
internal static class CompositionWords
{
    private static readonly string[] Keys = [FilterQuery.SearchKey, "format", "use", FilterQuery.SortKey, FilterQuery.FolderKey];

    public static string Format(CompositionCard card, IStringLocalizer<CompositionsText> t) =>
        card.Doc is { W: 1920, H: 1080 } ? t["Landscape"]
        : card.Doc is { W: 1080, H: 1920 } ? t["Portrait"]
        : CompositionFormats.PartKey(card.Doc.W, card.Doc.H) is { } part ? t["Part_" + part]
        : $"{card.Doc.W} × {card.Doc.H}";

    /// <summary>The page, as the drawings of the back-office read it.</summary>
    public static string Page(CompositionCard card) => Applications.Write(card.Doc);

    /// <summary>The proportions of the page, « 1920 / 1080 ».</summary>
    public static string Ratio(CompositionCard card) => FormattableString.Invariant($"{card.Doc.W} / {card.Doc.H}");

    public static string Use(CompositionCard card, IStringLocalizer<CompositionsText> t) => card.Lists.Count switch
    {
        0 => t["UsedNone"],
        1 => t["UsedOne"],
        var n => t["UsedMany", n],
    };

    public static string Updated(DateTimeOffset at, DateTimeOffset now, IStringLocalizer<CompositionsText> t)
    {
        var ago = now - at;
        return ago.TotalMinutes < 1 ? t["UpdatedNow"]
            : ago.TotalHours < 1 ? t["UpdatedMinutes", (int)ago.TotalMinutes]
            : ago.TotalDays < 1 ? t["UpdatedHours", (int)ago.TotalHours]
            : ago.TotalDays < 2 ? t["UpdatedYesterday"]
            : ago.TotalDays < 7 ? t["UpdatedDays", (int)ago.TotalDays]
            : t["UpdatedOn", at.ToString("d MMMM yyyy", CultureInfo.CurrentCulture)];
    }

    public static FilterQuery Query(string uri) => FilterQuery.Read("/compositions", uri, Keys);

    /// <summary>The cards the address asks for: search by name, format, use; the last changed first, or by name.</summary>
    public static IReadOnlyList<CompositionCard> Filter(IReadOnlyList<CompositionCard> cards, FilterQuery query)
    {
        IEnumerable<CompositionCard> shown = cards;
        if (query.Search is { } search)
        {
            shown = shown.Where(c => c.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        }

        shown = query["format"] switch
        {
            "landscape" => shown.Where(c => !c.IsPortrait && !IsPart(c)),
            "portrait" => shown.Where(c => c.IsPortrait && !IsPart(c)),
            "parts" => shown.Where(IsPart),
            _ => shown,
        };
        shown = query["use"] switch
        {
            "yes" => shown.Where(c => c.Lists.Count > 0),
            "no" => shown.Where(c => c.Lists.Count == 0),
            _ => shown,
        };
        return (query[FilterQuery.SortKey] == "name" ? shown.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase) : shown.OrderByDescending(c => c.UpdatedAt)).ToList();
    }

    private static bool IsPart(CompositionCard card) => CompositionFormats.PartKey(card.Doc.W, card.Doc.H) is not null;

    public static IReadOnlyList<FilterGroup> Groups(FilterQuery query, IStringLocalizer<CompositionsText> t) =>
    [
        new(t["GroupFormat"], [query.Option("format", "landscape", t["Landscape"]), query.Option("format", "portrait", t["Portrait"]), query.Option("format", "parts", t["FilterParts"])]),
        new(t["GroupUse"], [query.Option("use", "yes", t["UseYes"]), query.Option("use", "no", t["UseNo"])]),
        FilterGroup.Sorting(query.Sort(null, t["SortRecent"]), query.Sort("name", t["SortName"])),
    ];
}
