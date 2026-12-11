using Linkivi.Screens.Scenes;
using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages.Scenes;

/// <summary>The search and the « Filtres » panel of Scènes (scenes.md, rule 3): format, and whether screens show it.</summary>
internal static class SceneFilters
{
    private static readonly string[] Keys = [FilterQuery.SearchKey, "format", "screens", FilterQuery.FolderKey];

    public static FilterQuery Query(string uri) => FilterQuery.Read("/scenes", uri, Keys);

    public static IReadOnlyList<FilterGroup> Groups(FilterQuery query, IStringLocalizer t) =>
    [
        new(t["FilterFormat"], [query.Option("format", "landscape", t["Landscape"]), query.Option("format", "portrait", t["Portrait"])]),
        new(t["FilterUse"], [query.Option("screens", "yes", t["OnScreens"]), query.Option("screens", "no", t["OnNoScreen"])]),
    ];

    public static IReadOnlyList<SceneRow> Apply(IReadOnlyList<SceneRow> scenes, FilterQuery query) =>
        scenes.Where(s => query.Search is not { } search || s.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .Where(s => query["format"] switch
            {
                "landscape" => s.Orientation == ScreenOrientation.Landscape,
                "portrait" => s.Orientation == ScreenOrientation.Portrait,
                _ => true,
            })
            .Where(s => query["screens"] switch
            {
                "yes" => s.Screens.Count > 0,
                "no" => s.Screens.Count == 0,
                _ => true,
            })
            .ToList();
}
