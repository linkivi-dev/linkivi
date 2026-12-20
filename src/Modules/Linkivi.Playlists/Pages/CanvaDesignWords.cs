using Linkivi.Canva.Contracts;
using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>What the tab « Canva » of the page Médias says of a design (medias.md, rules 18 and 19).</summary>
internal static class CanvaDesignWords
{
    /// <summary>« Présentation · 6 pages · paysage », « Vidéo · paysage ».</summary>
    public static string Meta(CanvaDesign design, IStringLocalizer<CanvaPageText> text)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(text);
        var shape = text[CanvaShapes.ShapeKey(design)];
        return design.Kind == CanvaDesignKind.Video ? text["MetaVideo", shape]
            : design.Pages == 1 ? text["MetaOnePage", text[CanvaShapes.KindLabel(design.Kind)], shape]
            : text["MetaPages", text[CanvaShapes.KindLabel(design.Kind)], design.Pages, shape];
    }

    /// <summary>« Dans aucune liste », « Dans 1 liste », « Dans 3 listes ».</summary>
    public static string Usage(int count, IStringLocalizer<CanvaMediaText> text) => count switch
    {
        0 => text["UsageNone"],
        1 => text["UsageOne"],
        var n => text["UsageMany", n],
    };

    /// <summary>The lists in the usage bubble, each with its number of screens.</summary>
    public static IReadOnlyList<UsageRow> Rows(IReadOnlyList<CanvaDesignUser> users, IStringLocalizer<CanvaMediaText> text) =>
        users.Select(u => new UsageRow(u.Name, $"/playlists/{u.PlaylistId}", Screens(u.Screens, text)) { Faint = u.Screens == 0 }).ToList();

    public static string Screens(int count, IStringLocalizer<CanvaMediaText> text) => count switch
    {
        0 => text["ScreensNone"],
        1 => text["ScreensOne"],
        var n => text["ScreensMany", n],
    };
}
