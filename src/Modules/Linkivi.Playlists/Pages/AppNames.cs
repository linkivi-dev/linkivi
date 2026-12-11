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
        _ => "AppImage",
    };

    public static string Hint(string app) => Name(app) + "Hint";

    public static string About(string app) => Name(app) + "About";
}
