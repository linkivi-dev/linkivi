namespace Linkivi.Playlists.Pages;

/// <summary>
/// A tile of the Store: its text keys (Cat{Key}, Cat{Key}Sub, Cat{Key}Hint, Cat{Key}Long), its icon and colour (charte, « Icônes d'applications »),
/// the miniature of what it shows (<see cref="Preview"/>, a class of store.css), its short hints and the settings it offers.
/// </summary>
public sealed record CatalogueItem(string Key, string Icon, string Color, string Preview, string? Letters = null, string? Installed = null)
{
    /// <summary>The file of its official logo in wwwroot/app-logos, as is, on white.</summary>
    public string? Logo { get; init; }

    /// <summary>Icon and text key of each hint (« Hors ligne », « Compte Google »…).</summary>
    public IReadOnlyList<(string Icon, string Text)> Hints { get; init; } = [];

    /// <summary>The colour behind its mark in the Store; its own unless its logo stands on white.</summary>
    public string Tint { get; init; } = Color;

    /// <summary>Text keys of the settings it offers, shown on its page.</summary>
    public IReadOnlyList<string> Settings { get; init; } = [];
}

/// <summary>A group of the Store, under its title key, with the icon of its entry in the rail.</summary>
public sealed record CatalogueGroup(string Title, string Icon, IReadOnlyList<CatalogueItem> Items);

/// <summary>
/// What Linkivi has and plans (applications.md, rules 18 and 19): the installed applications, then those to come, shown « Bientôt »
/// until they exist; an abandoned one leaves this list.
/// </summary>
internal static class Catalogue
{
    private static readonly (string, string) Offline = ("wifi-off", "HintOffline");
    private static readonly (string, string) Sound = ("volume", "HintSound");
    private static readonly (string, string) Shapes = ("portrait", "HintShapes");
    private static readonly (string, string) Address = ("link", "HintAddress");
    private static readonly (string, string) Hourly = ("rotate-cw", "HintHourly");
    private static readonly (string, string) HalfHour = ("rotate-cw", "HintHalfHour");

    /// <summary>The key of the Store's tile of an application (« Weather » for « weather »).</summary>
    public static string? KeyOf(string application) =>
        ItemOf(application)?.Key;

    public static CatalogueItem? ItemOf(string application) =>
        Applications.SelectMany(g => g.Items).FirstOrDefault(i => i.Installed == application);

    /// <summary>What a hint is about, by its icon: the text key above it on the application's page.</summary>
    public static string FactOf(string icon) => icon switch
    {
        "wifi-off" => "FactOffline",
        "volume" => "FactSound",
        "portrait" => "FactShapes",
        "link" => "FactGive",
        "lock" => "FactConnect",
        _ => "FactUpdate",
    };

    public static readonly IReadOnlyList<CatalogueGroup> Applications =
    [
        new("GroupMedia", "image",
        [
            new("Image", "image", "#F0A92E", "pv-photo", Installed: Playlists.Applications.Image)
            {
                Hints = [Offline, Shapes], Settings = ["Duration", "Period", "Motion", "Framing", "ContentName"],
            },
            new("Video", "play", "#7B5CC4", "pv-video", Installed: Playlists.Applications.Video)
            {
                Hints = [Offline, Sound], Settings = ["Sound", "Clip", "Plays", "Period", "Framing", "ContentName"],
            },
            new("ImageSlides", "images", "#F0A92E", "pv-stack", Installed: Playlists.Applications.ImageSlides)
            {
                Hints = [Offline, Shapes], Settings = ["Duration", "Order", "Transition", "Motion", "Framing", "Period", "ContentName"],
            },
            new("VideoSlides", "videos", "#7B5CC4", "pv-film", Installed: Playlists.Applications.VideoSlides)
            {
                Hints = [Offline, Sound], Settings = ["Order", "Transition", "Sound", "Clip", "Framing", "Period", "ContentName"],
            },
            new("Immich", "image", "#FFFFFF", "pv-immich", Installed: Playlists.Applications.Immich)
            {
                Tint = "#4250AF",
                Hints = [("lock", "HintImmich"), Offline, ("rotate-cw", "HintAuto")],
                Settings = ["ImmichAlbum", "ImmichItems", "Order", "Duration", "Sound", "Transition", "Period", "Framing", "ContentName"],
            },
        ]),
        new("GroupCreate", "apps",
        [
            new("Composition", "apps", "#4F6BED", "pv-composition", Installed: Playlists.Applications.Composition)
            {
                Hints = [Offline, Shapes], Settings = ["Duration", "Composer"],
            },
        ]),
        new("GroupSocial", "users",
        [
            new("LinkedIn", "user", "#0A66C2", "pv-li", "in") { Hints = [("lock", "HintLinkedIn"), Hourly] },
            new("Instagram", "eye", "#D6266B", "pv-ig") { Hints = [("lock", "HintInstagram"), Hourly] },
        ]),
        new("GroupDocuments", "journal",
        [
            new("Canva", "image", "#00A3B4", "pv-canva", Installed: Playlists.Applications.Canva)
            {
                Hints = [("lock", "HintCanva"), Offline, ("rotate-cw", "HintAuto")],
                Settings = ["CanvaDesign", "CanvaPages", "PageDuration", "Transition", "Period", "Framing", "ContentName"],
            },
            new("GoogleSlides", "landscape", "#F4B400", "pv-slide", Installed: Playlists.Applications.GoogleSlides)
            {
                Hints = [("lock", "HintGoogle"), Offline, ("rotate-cw", "HintAuto")],
                Settings = ["GoogleFile", "GoogleSlides", "SlideDuration", "Transition", "Period", "Framing", "ContentName"],
            },
            new("GoogleSheets", "layout", "#34A853", "pv-sheet", Installed: Playlists.Applications.GoogleSheets)
            {
                Hints = [("lock", "HintGoogle"), Offline, ("rotate-cw", "HintTen")],
                Settings = ["SheetCells", "SheetLook", "SheetRows", "SheetDuration", "SheetTime", "Period", "ContentName"],
            },
            new("GoogleDocs", "journal", "#4285F4", "pv-doc", Installed: Playlists.Applications.GoogleDocs)
            {
                Hints = [("lock", "HintGoogle"), Offline, ("rotate-cw", "HintAuto")],
                Settings = ["DocFile", "DocLayout", "DocSpeed", "DocMargins", "DocBackground", "Period", "ContentName"],
            },
            new("GoogleDrive", "folder", "#FFFFFF", "pv-drive", Installed: Playlists.Applications.GoogleDrive)
            {
                Tint = "#188038",
                Hints = [("lock", "HintGoogle"), Offline, ("rotate-cw", "HintAuto")],
                Settings = ["DriveFiles", "Order", "Duration", "Sound", "Transition", "Period", "Framing", "ContentName"],
            },
            new("PowerPoint", "landscape", "#C43E1C", "pv-slide") { Logo = "powerpoint.svg", Hints = [("lock", "HintMicrosoft")] },
            new("Excel", "layout", "#107C41", "pv-sheet") { Logo = "excel.svg", Hints = [("lock", "HintMicrosoft")] },
            new("Word", "journal", "#185ABD", "pv-doc") { Logo = "word.svg", Hints = [("lock", "HintMicrosoft")] },
            new("OneDrive", "cloud", "#0F6CBD", "pv-drive") { Logo = "onedrive.svg", Hints = [("lock", "HintMicrosoft")] },
        ]),
        new("GroupTeam", "message",
        [
            new("CalendarLink", "calendar", "#2FA66A", "pv-agenda") { Hints = [("link", "HintCalendarLink")] },
            new("GoogleCalendar", "calendar", "#4285F4", "pv-agenda") { Logo = "google-calendar.svg", Hints = [("lock", "HintGoogle")] },
            new("Teams", "message", "#5059C9", "pv-teams") { Logo = "teams.svg", Hints = [("lock", "HintMicrosoft")] },
            new("OutlookCalendar", "calendar", "#0F6CBD", "pv-agenda") { Logo = "outlook.svg", Hints = [("lock", "HintMicrosoft")] },
        ]),
        new("GroupWeb", "globe",
        [
            new("HtmlPage", "code", "#8A3F7C", "pv-html", Installed: Playlists.Applications.HtmlPage)
            {
                Hints = [("link", "HintOwnPage"), Offline, ("rotate-cw", "HintPublish")],
                Settings = ["PageCode", "Duration", "Transition", "PageReload", "Period", "ContentName"],
            },
            new("Rss", "rss", "#F2541B", "pv-rss", Installed: Playlists.Applications.Rss) { Hints = [Address, ("rotate-cw", "HintQuarter")] },
            new("Weather", "cloud-sun", "#3D63F2", "pv-weather", Installed: Playlists.Applications.Weather)
            {
                Hints = [Offline, HalfHour], Settings = ["WeatherPlace", "WeatherShow", "WeatherUnit", "WeatherSpot"],
            },
        ]),
    ];
}

/// <summary>Where an application stands in the Store (rule 18).</summary>
public enum StoreState
{
    /// <summary>On for the company: says where it serves.</summary>
    Installed,

    /// <summary>Exists but is off for the company: « Installer ».</summary>
    Available,

    /// <summary>Planned, not there yet: no button.</summary>
    Soon,

    /// <summary>Exists, but its provider is not plugged in the console: padlock, no « Installer » (rule 98).</summary>
    Locked,

    /// <summary>The offer of the company does not have it: « Pro », no « Installer » (rule 140).</summary>
    NeedsPro,

    /// <summary>Installed, but its provider was unplugged: padlock, « Désinstaller » stays (rule 98).</summary>
    Unavailable,
}
