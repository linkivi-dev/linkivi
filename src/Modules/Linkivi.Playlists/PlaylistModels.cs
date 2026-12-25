using Linkivi.Playlists.Contracts;

namespace Linkivi.Playlists;

internal enum PlaylistOutcome
{
    Done,
    NotFound,
    Changed,
    NameMissing,
    NameTooLong,
    NothingChosen,
    InUse,
    TooLong,
}

/// <summary>
/// A playlist on the Playlists page (rule 5): the media of its first four images make the mosaic; the zones of its screens,
/// its videos and its last change serve the « Filtres » panel; its screens fill the usage tag (rule 17).
/// </summary>
public sealed record PlaylistCard(Guid Id, string Name, int Contents, int LoopSeconds, int Screens, IReadOnlyList<Guid> Mosaic)
{
    public IReadOnlyList<Guid> Zones { get; init; } = [];

    /// <summary>The screens of the zones the person sees, by name; the others are only counted (listes.md, rule 17).</summary>
    public IReadOnlyList<PlaylistScreen> Visible { get; init; } = [];

    public bool HasVideo { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>
/// A content of the draft, with the moment it starts in the loop, its settings and the media it shows (for a video, its
/// length in seconds). <paramref name="Name"/> is the name in the playlist, <paramref name="MediaName"/> the media's.
/// </summary>
public sealed record ContentView(
    Guid Id, string Application, int DurationSeconds, int StartsAt, Guid? MediaId, string Name, int Width, int Height, double? MediaSeconds,
    string MediaName, ContentSettings Settings)
{
    public bool IsVideo => Application == Applications.Video;

    public bool IsComposition => Application == Applications.Composition;

    /// <summary>A Diaporama images or Diaporama vidéos content (applications.md, rules 33 to 43).</summary>
    public bool IsSlideshow => Applications.IsSlideshow(Application);

    /// <summary>A Flux RSS content (applications.md, rules 46 to 57).</summary>
    public bool IsRss => Application == Applications.Rss;

    /// <summary>A Météo content (applications.md, rules 71 to 76).</summary>
    public bool IsWeather => Application == Applications.Weather;

    /// <summary>A design of the company's Canva account (applications.md, rules 88 to 93).</summary>
    public bool IsCanva => Application == Applications.Canva;

    /// <summary>A presentation of the company's Google account (applications.md, rules 120 to 130).</summary>
    public bool IsGoogleSlides => Application == Applications.GoogleSlides;

    /// <summary>A document of the company's Google account (applications.md, rule 129).</summary>
    public bool IsGoogleDocs => Application == Applications.GoogleDocs;

    public bool IsGoogleSheets => Application == Applications.GoogleSheets;

    /// <summary>Files of the company's Google Drive (applications.md, rule 130).</summary>
    public bool IsGoogleDrive => Application == Applications.GoogleDrive;

    /// <summary>A web page written or imported by the company (applications.md, rules 139 to 150).</summary>
    public bool IsHtmlPage => Application == Applications.HtmlPage;

    /// <summary>An album of the company's Immich server (applications.md, rules 108 to 117).</summary>
    public bool IsImmich => Application == Applications.Immich;

    /// <summary>A scene played for its duration (scenes.md, rule 18).</summary>
    public bool IsScene => Application == Applications.Scene;

    /// <summary>The scene a Scene content plays, and the scene as it is now (null when it is gone).</summary>
    public Guid? SceneId { get; init; }

    public SceneSummary? Scene { get; init; }

    /// <summary>The settings of a Flux RSS content; null for another content.</summary>
    public RssSettings? Rss { get; init; }

    /// <summary>The settings of a Météo content; null for another content.</summary>
    public WeatherSettings? Weather { get; init; }

    /// <summary>The settings of a Canva content; null for another content.</summary>
    public CanvaSettings? Canva { get; init; }

    /// <summary>The settings of a Google Slides content; null for another content.</summary>
    public GoogleSlidesSettings? GoogleSlides { get; init; }

    /// <summary>The settings of a Google Docs content; null for another content.</summary>
    public GoogleDocsSettings? GoogleDocs { get; init; }

    /// <summary>What a Google Slides and a Google Docs content share: the file and its copies; null for another content.</summary>
    public GooglePagesSettings? GooglePages => (GooglePagesSettings?)GoogleSlides ?? GoogleDocs;

    /// <summary>A content copied from Canva or Google in the background: its row shows a mark, then its first picture.</summary>
    public bool IsCopied => IsCanva || GooglePages is not null || IsGoogleDrive;

    /// <summary>The file, the cells and the look of a Google Sheets content; null for another application.</summary>
    public GoogleSheetsSettings? GoogleSheets { get; init; }

    /// <summary>The files of a Google Drive content; null for another application.</summary>
    public GoogleDriveSettings? GoogleDrive { get; init; }

    /// <summary>The settings of an « Album Immich » content; null for another content.</summary>
    public ImmichSettings? Immich { get; init; }

    /// <summary>The settings of a Page HTML content; null for another content.</summary>
    public HtmlPages.HtmlPageSettings? HtmlPage { get; init; }

    /// <summary>The name of the page it shows and its package as last saved; null once the page is gone.</summary>
    public string? HtmlPageName { get; init; }

    public Guid? HtmlDocumentId { get; init; }

    /// <summary>The settings of a slideshow; null for another content.</summary>
    public SlideshowSettings? Slides { get; init; }

    /// <summary>Where the media of an Image or a Vidéo, or the first one of a slideshow, comes from; null for the library (applications.md, rule 137).</summary>
    public Picked.PickedView? Picked { get; init; }

    /// <summary>The files of an Image, a Vidéo or a slideshow that come from a source.</summary>
    public IReadOnlyList<Picked.PickedView> Origins => IsSlideshow ? Clips.Select(c => c.Picked).OfType<Picked.PickedView>().ToList() : Picked is null ? [] : [Picked];

    /// <summary>The media of a slideshow, in order, with what the window needs to show them.</summary>
    public IReadOnlyList<SlideClip> Clips { get; init; } = [];

    /// <summary>The composition of the library a Composition content uses (compositions.md, rule 1).</summary>
    public Guid? CompositionId { get; init; }

    /// <summary>A composition's page, as JSON, drawn by the composition engine for its thumbnail and preview (ADR 0022).</summary>
    public string? Page { get; init; }

    /// <summary>The other lists that use the same composition, by name (rule 1 sexies).</summary>
    public IReadOnlyList<string> AlsoIn { get; init; } = [];

    /// <summary>The length of the video, to the second above; 0 while it is being prepared.</summary>
    public int VideoLength => Picked is { Waiting: true } ? 0 : Applications.LengthOf(MediaSeconds);
}

/// <summary>A media of a slideshow as the window shows it: its name, its size and, for a video, its length in seconds (0 for an image).</summary>
public sealed record SlideClip(SlideshowMedia Media, string Name, int Width, int Height, int Length)
{
    /// <summary>Where it comes from; null for a media of the library (applications.md, rule 137).</summary>
    public Picked.PickedView? Picked { get; init; }
}

public sealed record PlaylistView(
    Guid Id, string Name, uint Version, IReadOnlyList<ContentView> Contents, IReadOnlyList<PlaylistScreen> Screens)
{
    public int LoopSeconds => Contents.Sum(c => c.DurationSeconds);
}
