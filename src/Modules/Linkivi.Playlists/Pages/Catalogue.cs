namespace Linkivi.Playlists.Pages;

/// <summary>A tile of the catalogue: its text keys (Cat{Key}, Cat{Key}Hint), its icon and colour (charte, « Icônes d'applications »).</summary>
public sealed record CatalogueItem(string Key, string Icon, string Color, string? Letters = null, string? Installed = null);

/// <summary>A group of the catalogue, under its title key.</summary>
public sealed record CatalogueGroup(string Title, IReadOnlyList<CatalogueItem> Items);

/// <summary>
/// What Linkivi has and plans (applications.md, rules 18 and 19): the installed applications, then those to come, shown « Bientôt »
/// until they exist; an abandoned one leaves this list.
/// </summary>
internal static class Catalogue
{
    public static readonly IReadOnlyList<CatalogueGroup> Applications =
    [
        new("GroupMedia",
        [
            new("Image", "image", "#F0A92E", Installed: Playlists.Applications.Image),
            new("Video", "play", "#7B5CC4", Installed: Playlists.Applications.Video),
            new("ImageSlides", "image", "#F0A92E"),
            new("VideoSlides", "play", "#7B5CC4"),
        ]),
        new("GroupSocial", [new("LinkedIn", "user", "#0A66C2", "in"), new("Instagram", "eye", "#D6266B")]),
        new("GroupDocuments", [new("GoogleDocs", "journal", "#1A73E8"), new("GoogleSlides", "landscape", "#F4B400")]),
        new("GroupWeb", [new("WebPage", "globe", "#3A9399"), new("YouTube", "play", "#E3261D"), new("Rss", "link", "#F2541B")]),
    ];

    public static readonly IReadOnlyList<CatalogueGroup> Widgets =
    [
        new("GroupInfo", [new("Clock", "clock", "#0B1F3A"), new("Weather", "sun", "#3D63F2")]),
        new("GroupMessages", [new("Ticker", "edit", "#4F6BED", "Aa"), new("QrCode", "copy", "#5A6B80")]),
    ];
}
