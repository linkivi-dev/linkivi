namespace Linkivi.Playlists.Pages;

/// <summary>The text keys of an application: its name, its hint in the applications column, its line in the settings.</summary>
internal static class AppNames
{
    public static string Name(string app) => app switch
    {
        Applications.Video => "AppVideo",
        Applications.Composition => "AppComposition",
        Applications.ImageSlides => "AppImageSlides",
        Applications.VideoSlides => "AppVideoSlides",
        Applications.Rss => "AppRss",
        Applications.Scene => "AppScene",
        Applications.Weather => "AppWeather",
        Applications.Canva => "AppCanva",
        Applications.GoogleSlides => "AppGoogleSlides",
        Applications.GoogleSheets => "AppGoogleSheets",
        Applications.GoogleDocs => "AppGoogleDocs",
        Applications.GoogleDrive => "AppGoogleDrive",
        Applications.Immich => "AppImmich",
        _ => "AppImage",
    };

    /// <summary>
    /// The applications in their groups, as in the Store (applications.md, rule 18): Médias, Créer, Web et infos, Documents; a group
    /// without application is left out.
    /// </summary>
    public static IEnumerable<(string Group, IReadOnlyList<T> Items)> Grouped<T>(IEnumerable<T> items, Func<T, string> app)
    {
        var all = items.ToList();
        return new (string Group, IReadOnlyList<T> Items)[]
        {
            ("GroupMedia", all.Where(i => app(i) is Applications.Image or Applications.Video or Applications.ImageSlides or Applications.VideoSlides or Applications.Immich).ToList()),
            ("GroupCreate", all.Where(i => app(i) == Applications.Composition).ToList()),
            ("GroupWeb", all.Where(i => app(i) is Applications.Rss or Applications.Weather).ToList()),
            ("GroupDocuments", all.Where(i => app(i) is Applications.Canva or Applications.GoogleSlides or Applications.GoogleSheets or Applications.GoogleDocs or Applications.GoogleDrive).ToList()),
        }.Where(g => g.Items.Count > 0);
    }

    public static string Hint(string app) => Name(app) + "Hint";

    /// <summary>The name of the row an application makes while it is dragged into a list, before its media is chosen.</summary>
    public static string NewName(string app) => Name(app) + "New";

    public static string About(string app) => Name(app) + "About";
}
