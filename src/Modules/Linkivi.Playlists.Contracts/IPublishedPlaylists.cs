namespace Linkivi.Playlists.Contracts;

/// <summary>
/// A playlist as a screen chooses it: <paramref name="Revision"/> is its published revision, null while it was never
/// published; <paramref name="ToPublish"/> says its contents changed since (spec listes.md, rule 6; ecrans.md, rule 17).
/// </summary>
public sealed record PlaylistSummary(Guid Id, string Name, int? Revision, bool ToPublish)
{
    /// <summary>The scenes its draft plays as contents (scenes.md, rule 18): such a playlist may not play in a part of a scene (rule 7 ter).</summary>
    public IReadOnlyList<Guid> Scenes { get; init; } = [];

    /// <summary>The first image or video of its draft, shown beside its name wherever a playlist is chosen (interface.md, rule 13); null when it has none.</summary>
    public Guid? Cover { get; init; }

    /// <summary>The number of contents of its draft.</summary>
    public int Contents { get; init; }
}

/// <summary>
/// A published content: the application, its duration, for an image or a video the media it shows, and how it is shown.
/// A composition has its page instead (<see cref="Page"/>, JSON of the document, ADR 0022); <see cref="Media"/> are all the
/// media the content shows, its own or those of its page. A slideshow is published as one content per media, in order
/// (applications.md, rule 38): <see cref="Transition"/> says how each one comes in, « fade », « slide », « fade-black » or « none »,
/// and <see cref="Shuffle"/> names the slideshow they belong to when its order is random, so that the player mixes them at each lap.
/// </summary>
public sealed record PublishedContent(string Application, int DurationSeconds, Guid? MediaId, ContentLook Look)
{
    public const string Image = "image";

    public const string Video = "video";

    public const string Composition = "composition";

    public const string Rss = "rss";

    /// <summary>A scene played as a content of a playlist, for its duration (scenes.md, rule 18).</summary>
    public const string Scene = "scene";

    /// <summary>A web page written or imported by the company (applications.md, rules 139 to 150).</summary>
    public const string HtmlPage = "html-page";

    /// <summary>The scene a Scene content plays; null otherwise.</summary>
    public Guid? SceneId { get; init; }

    public string? Page { get; init; }

    public string Transition { get; init; } = "fade";

    /// <summary>How long the transition takes: « slow », « normal » or « fast » (applications.md, rule 39 bis).</summary>
    public string TransitionSpeed { get; init; } = "normal";

    public string? Shuffle { get; init; }

    /// <summary>A Flux RSS content: the feed and how its articles are shown (applications.md, rules 46 to 54); null otherwise.</summary>
    public FeedShow? Feed { get; init; }

    /// <summary>A Météo content: the place and how its weather is shown (applications.md, rules 71 to 75); null otherwise.</summary>
    public WeatherShow? Weather { get; init; }

    /// <summary>A Google Sheets content: the cells and how they are drawn (applications.md, rule 128); null otherwise.</summary>
    public TableShow? Table { get; init; }

    /// <summary>A Google Docs content: its pages and how they are shown (applications.md, rule 129); null otherwise.</summary>
    public DocumentShow? Document { get; init; }

    /// <summary>A Page HTML content: the package of the page as published and how it is shown (applications.md, rule 146); null otherwise.</summary>
    public HtmlShow? Html { get; init; }

    public IReadOnlyList<Guid> Media { get; init; } = MediaId is { } media ? [media] : [];
}

/// <summary>
/// How an Image or Video content is shown (spec applications.md, rules 4 to 8). <paramref name="Fit"/> is « whole » or
/// « fill »; <paramref name="Background"/> « blur », « black » or a colour « #RRGGBB »; <paramref name="FocusX"/> and <paramref name="FocusY"/> the point
/// kept when filling, in percent; <paramref name="Motion"/> « none », « zoom-in » or « zoom-out »; <paramref name="Start"/>
/// and <paramref name="End"/> the extract of a video in seconds (null: its end), played again until the duration ends;
/// <paramref name="Volume"/> 0 without sound, up to 100; the content is shown only from <paramref name="From"/> to
/// <paramref name="To"/>, both included, when given.
/// </summary>
public sealed record ContentLook(
    string Fit, string Background, int FocusX, int FocusY, string Motion, int Start, int? End, int Volume, DateOnly? From, DateOnly? To)
{
    public static readonly ContentLook Default = new("whole", "blur", 50, 50, "none", 0, null, 0, null, null);
}

/// <summary>
/// How a Flux RSS content shows its feed (applications.md, rules 53 and 54): <paramref name="Presentation"/> « article », « list » or
/// « cover »; the <paramref name="Articles"/> most recent, each for <paramref name="SecondsPerArticle"/>; what each article shows; a QR code
/// to the article; <paramref name="Look"/> « dark », « light » or « color ».
/// </summary>
public sealed record FeedShow(
    string Address, string Presentation, int Articles, int SecondsPerArticle, bool Image, bool Summary, bool Date, bool Source, bool Qr, string Look);

/// <summary>
/// How a Météo content shows the weather of a place (applications.md, rules 72 to 75): its <paramref name="Place"/> name and point;
/// <paramref name="Presentation"/> « today » or « days » (and the next 4 days); the wind, the rain, the humidity and the time of the reading
/// shown or not; <paramref name="Unit"/> « c » or « f »; <paramref name="Look"/> « dark », « light » or « color ».
/// </summary>
public sealed record WeatherShow(
    string Place, double Latitude, double Longitude, string Presentation, bool Wind, bool Rain, bool Humidity, bool Time, string Unit, string Look);

/// <summary>
/// How a Google Sheets content shows its table (applications.md, rule 128): the <paramref name="Range"/> (null: every cell) of the
/// <paramref name="Tab"/> of a file; its <paramref name="Title"/>; <paramref name="Header"/> when the first row gives the titles; the rows and the
/// seconds of each page; the time of the reading shown or not; <paramref name="Look"/> « dark », « light », « color » or « sheet ».
/// </summary>
public sealed record TableShow(
    string FileId, int Tab, string? Range, string Title, bool Header, int RowsPerPage, int SecondsPerPage, bool Time, string Look);

/// <summary>
/// How a Google Docs content shows its document (applications.md, rule 129): <paramref name="Layout"/> « scroll » (from the start to the end,
/// once, while the content lasts), « two » or « one » page at a time, each for <paramref name="SecondsPerView"/>; <paramref name="Background"/>
/// (« #RRGGBB ») around the pages.
/// </summary>
public sealed record DocumentShow(IReadOnlyList<DocumentPage> Pages, string Layout, int SecondsPerView, string Background);

/// <summary>
/// A page of a document: its image, its height for a width of 1, and the part of it that is shown, in shares of the page (0, 0, 1 and 1 for
/// the whole page).
/// </summary>
public sealed record DocumentPage(Guid MediaId, double Ratio, double Left, double Top, double Right, double Bottom);

/// <summary>
/// The page of a Page HTML content (applications.md, rule 146): <paramref name="DocumentId"/> is its package, which never changes (ADR 0053);
/// <paramref name="Reload"/> says that it starts again each time the content comes.
/// </summary>
public sealed record HtmlShow(Guid DocumentId, bool Reload);

/// <summary>The packages of the pages the company wrote or imported, for its screens (ADR 0053).</summary>
public interface IHtmlDocuments
{
    /// <summary>The package, as JSON, or null when it does not exist.</summary>
    Task<Stream?> OpenAsync(Guid documentId, CancellationToken cancellationToken = default);
}

/// <summary>A page that a screen could not show the last time it tried (applications.md, rule 149).</summary>
public sealed record BlockedPage(Guid DocumentId, string Screen, Guid ZoneId);

/// <summary>What the screens say of the pages they show.</summary>
public interface IBlockedPages
{
    Task<IReadOnlyList<BlockedPage>> ListAsync(CancellationToken cancellationToken = default);
}

/// <summary>The published version of a playlist, the only one screens show (spec listes.md, rule 7).</summary>
public sealed record PublishedPlaylist(Guid Id, string Name, int Revision, IReadOnlyList<PublishedContent> Contents);

/// <summary>
/// The playlists of the current organization, read by the screens. Nobody needs to be signed in: a
/// screen reads the playlist it shows.
/// </summary>
public interface IPublishedPlaylists
{
    /// <summary>Every playlist, by name, published or not (rule 9).</summary>
    Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>The published version, or null when the playlist does not exist or was never published.</summary>
    Task<PublishedPlaylist?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The contents the playlist would show if it were published now, as <see cref="FindAsync"/> gives them: the preview of a screen
    /// (ecrans.md, rule 9 bis). Empty when the playlist does not exist or has no content.
    /// </summary>
    Task<IReadOnlyList<PublishedContent>> DraftAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Publishing, done only from the Screens page (spec ecrans.md, rule 17): freezes the contents of these playlists, empty ones too.</summary>
public interface IPlaylistPublisher
{
    Task PublishAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken = default);
}

/// <summary>A Canva design of a playlist whose first export is not done yet (applications.md, rule 102): a publication now leaves it out.</summary>
public sealed record PreparingContent(Guid PlaylistId, string Playlist, string Content);

/// <summary>What « Publier » warns of before it sends playlists (ecrans.md, rule 20).</summary>
public interface IPreparingContents
{
    /// <summary>The Canva designs of these playlists' drafts still in their first preparation.</summary>
    Task<IReadOnlyList<PreparingContent>> FindAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken = default);
}
