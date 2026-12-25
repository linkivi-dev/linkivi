using System.Text.Json;
using System.Text.Json.Serialization;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Compositions;

namespace Linkivi.Playlists;

/// <summary>
/// The applications a content can be: Image and Video, each showing a media of the library, their two Diaporamas, which show several
/// in a row (spec applications.md), and Composition (compositions.md).
/// </summary>
internal static class Applications
{
    public const string Image = Contracts.PublishedContent.Image;

    public const string Video = Contracts.PublishedContent.Video;

    public const string Composition = Contracts.PublishedContent.Composition;

    public const string ImageSlides = "slideshow-images";

    public const string VideoSlides = "slideshow-videos";

    /// <summary>A scene played for its duration (scenes.md, rule 18): not an application of the Store, always offered.</summary>
    public const string Scene = Contracts.PublishedContent.Scene;

    /// <summary>The latest articles of a feed (applications.md, rules 46 to 57).</summary>
    public const string Rss = "rss";

    /// <summary>The weather of a place (applications.md, rules 61 to 70), installed from the Store: its widget and its full-page content.</summary>
    public const string Weather = Contracts.IInstalledApplications.Weather;

    /// <summary>The designs of the company's Canva account (applications.md, rules 85 to 97), installed from the Store.</summary>
    public const string Canva = Contracts.IInstalledApplications.Canva;

    /// <summary>The albums of the company's Immich server (applications.md, rules 103 to 119), installed from the Store.</summary>
    public const string Immich = Contracts.IInstalledApplications.Immich;

    /// <summary>The presentations of the company's Google account (applications.md, rules 120 to 130), installed from the Store.</summary>
    public const string GoogleSlides = Contracts.IInstalledApplications.GoogleSlides;

    /// <summary>The tables of the spreadsheets of the company's Google account (applications.md, rule 128), installed from the Store.</summary>
    public const string GoogleSheets = Contracts.IInstalledApplications.GoogleSheets;

    /// <summary>The documents of the company's Google account (applications.md, rule 129), installed from the Store.</summary>
    public const string GoogleDocs = Contracts.IInstalledApplications.GoogleDocs;

    /// <summary>The images, videos and PDFs of the company's Google account (applications.md, rule 130), installed from the Store.</summary>
    public const string GoogleDrive = Contracts.IInstalledApplications.GoogleDrive;

    /// <summary>The web pages the company writes or imports (applications.md, rules 139 to 150), installed from the Store.</summary>
    public const string HtmlPage = Contracts.IInstalledApplications.HtmlPage;

    public const int MinSeconds = 1;

    /// <summary>The longest content, except a video, which may last as long as it is (rule 2).</summary>
    public const int MaxSeconds = 60 * 60;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>« image » or « video », the application that shows a media of this type.</summary>
    public static string Of(MediaType type) => type == MediaType.Video ? Video : Image;

    /// <summary>« slideshow-images » or « slideshow-videos », the application that shows several media of this type.</summary>
    public static string SlidesOf(MediaType type) => type == MediaType.Video ? VideoSlides : ImageSlides;

    public static bool IsSlideshow(string application) => application is ImageSlides or VideoSlides;

    /// <summary>The type of media an application shows: videos for Video and Diaporama vidéos, images otherwise.</summary>
    public static MediaType TypeOf(string application) => application is Video or VideoSlides ? MediaType.Video : MediaType.Image;

    public static string Write(ContentSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of an Image or Video content; null for another application.</summary>
    public static ContentSettings? Read(string application, string settings) =>
        application is Image or Video ? JsonSerializer.Deserialize<ContentSettings>(settings, Json) : null;

    /// <summary>The media an Image or Video content shows, or the first of a slideshow, of a Canva design, of a presentation or of a document (its thumbnail); null for another application.</summary>
    public static Guid? MediaOf(string application, string settings) =>
        application == Canva ? ReadCanva(application, settings) is { Played: [var page, ..] } ? page : null
        : IsGooglePages(application) ? ReadGooglePages(application, settings) is { Played: [var slide, ..] } ? slide : null
        : application == Immich ? ReadImmich(application, settings) is { Played: [var item, ..] } ? item.MediaId : null
        : application == GoogleDrive ? ReadGoogleDrive(application, settings) is { Played: [var picture, ..] } ? picture.MediaId : null
        : IsSlideshow(application) ? ReadSlideshow(application, settings) is { Media: [var first, ..] } ? first.MediaId : null : Read(application, settings)?.MediaId;

    /// <summary>The settings of a slideshow content; null for another application.</summary>
    public static SlideshowSettings? ReadSlideshow(string application, string settings) =>
        IsSlideshow(application) ? JsonSerializer.Deserialize<SlideshowSettings>(settings, Json) : null;

    public static string Write(SlideshowSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of a Flux RSS content; null for another application.</summary>
    public static RssSettings? ReadRss(string application, string settings) =>
        application == Rss ? JsonSerializer.Deserialize<RssSettings>(settings, Json) : null;

    public static string Write(RssSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of a Météo content; null for another application.</summary>
    public static WeatherSettings? ReadWeather(string application, string settings) =>
        application == Weather ? JsonSerializer.Deserialize<WeatherSettings>(settings, Json) : null;

    public static string Write(WeatherSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of a Canva content; null for another application.</summary>
    public static CanvaSettings? ReadCanva(string application, string settings) =>
        application == Canva ? JsonSerializer.Deserialize<CanvaSettings>(settings, Json) : null;

    public static string Write(CanvaSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of a Google Slides content; null for another application.</summary>
    public static GoogleSlidesSettings? ReadGoogleSlides(string application, string settings) =>
        application == GoogleSlides ? JsonSerializer.Deserialize<GoogleSlidesSettings>(settings, Json) : null;

    /// <summary>The settings of a Google Docs content; null for another application.</summary>
    public static GoogleDocsSettings? ReadGoogleDocs(string application, string settings) =>
        application == GoogleDocs ? JsonSerializer.Deserialize<GoogleDocsSettings>(settings, Json) : null;

    /// <summary>The applications whose contents show the pages of a Google file copied by Linkivi.</summary>
    public static bool IsGooglePages(string application) => application is GoogleSlides or GoogleDocs;

    /// <summary>The settings of a Google Slides or Google Docs content; null for another application.</summary>
    public static GooglePagesSettings? ReadGooglePages(string application, string settings) =>
        (GooglePagesSettings?)ReadGoogleSlides(application, settings) ?? ReadGoogleDocs(application, settings);

    public static string Write(GooglePagesSettings settings) => JsonSerializer.Serialize(settings, settings.GetType(), Json);

    /// <summary>The settings of a Google Sheets content; null for another application.</summary>
    public static GoogleSheetsSettings? ReadGoogleSheets(string application, string settings) =>
        application == GoogleSheets ? JsonSerializer.Deserialize<GoogleSheetsSettings>(settings, Json) : null;

    public static string Write(GoogleSheetsSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of a Google Drive content; null for another application.</summary>
    public static GoogleDriveSettings? ReadGoogleDrive(string application, string settings) =>
        application == GoogleDrive ? JsonSerializer.Deserialize<GoogleDriveSettings>(settings, Json) : null;

    public static string Write(GoogleDriveSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of an « Album Immich » content; null for another application.</summary>
    public static ImmichSettings? ReadImmich(string application, string settings) =>
        application == Immich ? JsonSerializer.Deserialize<ImmichSettings>(settings, Json) : null;

    public static string Write(ImmichSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The settings of a Page HTML content; null for another application.</summary>
    public static HtmlPages.HtmlPageSettings? ReadHtmlPage(string application, string settings) =>
        application == HtmlPage ? JsonSerializer.Deserialize<HtmlPages.HtmlPageSettings>(settings, Json) : null;

    public static string Write(HtmlPages.HtmlPageSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The first and last day, and the name, of a content of the media applications, of Flux RSS, of Météo and of the Google applications; null for a composition.</summary>
    public static (DateOnly? From, DateOnly? To, string? Name)? PeriodOf(string application, string settings) =>
        ReadRss(application, settings) is { } rss ? (rss.From, rss.To, rss.NameShown)
        : ReadWeather(application, settings) is { } weather ? (weather.From, weather.To, weather.Name ?? weather.Location)
        : ReadCanva(application, settings) is { } canva ? (canva.From, canva.To, canva.NameShown)
        : ReadGooglePages(application, settings) is { } google ? (google.From, google.To, google.NameShown)
        : ReadGoogleSheets(application, settings) is { } sheet ? (sheet.From, sheet.To, sheet.NameShown)
        : ReadGoogleDrive(application, settings) is { } drive ? (drive.From, drive.To, drive.NameShown)
        : ReadImmich(application, settings) is { } album ? (album.From, album.To, album.NameShown)
        : ReadHtmlPage(application, settings) is { } page ? (page.From, page.To, page.Name)
        : IsSlideshow(application)
            ? ReadSlideshow(application, settings) is { } slides ? (slides.From, slides.To, slides.Name) : null
            : Read(application, settings) is { } one ? (one.From, one.To, one.Name) : null;

    /// <summary>The settings of a Composition content; null for another application.</summary>
    public static CompositionSettings? ReadComposition(string application, string settings) =>
        application == Composition ? JsonSerializer.Deserialize<CompositionSettings>(settings, Json) : null;

    /// <summary>The composition of the library a Composition content uses; null for another application.</summary>
    public static Guid? CompositionOf(string application, string settings) => ReadComposition(application, settings)?.CompositionId;

    public static string Write(CompositionSettings settings) => JsonSerializer.Serialize(settings, Json);

    public static string Write(CompositionDocument document) => JsonSerializer.Serialize(document, Json);

    public static CompositionDocument ReadDocument(string json) => JsonSerializer.Deserialize<CompositionDocument>(json, Json) ?? new();

    /// <summary>Every media a content shows: the one of an Image or Video, all of a slideshow, those of a composition (compositions.md, rule 26).</summary>
    public static IEnumerable<Guid> MediaUsedBy(string application, string settings) =>
        application == Composition
            ? ReadComposition(application, settings)?.Doc.Media() ?? []
            : application == Canva
                ? ReadCanva(application, settings)?.Pages ?? []
            : IsGooglePages(application)
                ? ReadGooglePages(application, settings)?.Pages ?? []
            : application == GoogleDrive
                ? ReadGoogleDrive(application, settings)?.Files.SelectMany(f => f.Pages) ?? []
            : application == Immich
                ? ReadImmich(application, settings)?.Items.Select(i => i.MediaId) ?? []
            : IsSlideshow(application)
                ? ReadSlideshow(application, settings)?.Media.Select(m => m.MediaId) ?? []
                : MediaOf(application, settings) is { } media ? [media] : [];

    /// <summary>
    /// A content without the files still being prepared (applications.md, rule 135); null when nothing is left to show, or when a slideshow turned
    /// out longer than an hour once its videos were there.
    /// </summary>
    public static PublishedItem? Prepared(PublishedItem item, IReadOnlySet<Guid> placeholders)
    {
        if (ReadSlideshow(item.Application, item.Settings) is not { } slides)
        {
            return Read(item.Application, item.Settings) is { } settings && placeholders.Contains(settings.MediaId) ? null : item;
        }

        var ready = slides with { Media = slides.Media.Where(m => !placeholders.Contains(m.MediaId)).ToList() };
        var total = ready.TotalSeconds(item.Application);
        return ready.Media.Count == 0 || total > MaxSeconds ? null
            : ready.Media.Count == slides.Media.Count ? item
            : new PublishedItem(item.Application, total, Write(ready));
    }

    /// <summary>The length of a video, to the second above.</summary>
    public static int LengthOf(double? seconds) =>
        Math.Clamp((int)Math.Ceiling(seconds ?? MinSeconds), MinSeconds, ImportLimits.MaxVideoSeconds);

    public static string Serialize(IReadOnlyList<PublishedItem> items) => JsonSerializer.Serialize(items, Json);

    public static IReadOnlyList<PublishedItem> Deserialize(string? content) =>
        content is null ? [] : JsonSerializer.Deserialize<List<PublishedItem>>(content, Json) ?? [];
}
