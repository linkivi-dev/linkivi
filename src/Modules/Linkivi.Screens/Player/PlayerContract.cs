namespace Linkivi.Screens.Player;

/// <summary>A new pairing code, with the secret that becomes the screen's token once the code is typed.</summary>
public sealed record PairingCode(string Code, DateTimeOffset ExpiresAt, string Secret);

/// <summary>
/// What the device says about itself when it asks for a code (ecrans.md, rule 3 bis), all optional: <paramref name="Device"/>
/// is « browser », « android », « androidtv », « windows » or « raspberry »; <paramref name="Width"/> and <paramref name="Height"/> are the size of its picture in pixels.
/// </summary>
public sealed record PairingDevice(string? Device, int? Width, int? Height)
{
    public const int DeviceMaxLength = 20;

    public const int SizeMax = 20_000;

    /// <summary>What is kept: a known type, sizes between 1 and 20 000 pixels; anything else is dropped.</summary>
    internal (string? Device, int? Width, int? Height) Kept()
    {
        var device = Device is "browser" or "android" or "androidtv" or "windows" or "raspberry" ? Device : null;
        return Width is > 0 and <= SizeMax && Height is > 0 and <= SizeMax ? (device, Width, Height) : (device, null, null);
    }
}

/// <summary>Whether someone typed the code: the secret is then the screen's token.</summary>
public sealed record PairingStatus(bool Paired);

/// <summary>
/// What the screen shows: its name (neutral screen), its revision and its images and videos, in order.
/// <paramref name="Orientation"/> is « landscape » or « portrait »; <paramref name="Rotation"/> is how many
/// degrees, clockwise (0, 90 or 270), the player turns its picture when its device sends a landscape one
/// (players.md, rule 15). A player that does not know them shows everything in landscape.
/// <paramref name="Slots"/> are the schedules of the screen, the first that applies wins, at the time of
/// <paramref name="TimeZone"/> (IANA name; ecrans.md, rules 31 to 36; ADR 0020); outside them, the screen shows
/// <paramref name="Images"/>. A player that does not know them always shows <paramref name="Images"/>.
/// Before <paramref name="AwakeUntil"/>, the sleep slots are skipped: someone switched the screen back on (ecrans.md, rule 46;
/// ADR 0021). <paramref name="Widgets"/> are laid over everything the screen shows, at the time of <paramref name="TimeZone"/>
/// (players.md, rule 19); a player that does not know them ignores them.
/// </summary>
public sealed record PlayerState(
    string Name, string Revision, IReadOnlyList<PlayerImage> Images, string Orientation, int Rotation, string? TimeZone = null,
    IReadOnlyList<PlayerSlot>? Slots = null, DateTimeOffset? AwakeUntil = null, IReadOnlyList<PlayerWidget>? Widgets = null)
{
    public const string Landscape = "landscape";

    public const string Portrait = "portrait";

    /// <summary>
    /// The code of the hidden settings of the shells (organisations.md, rule 4 bis; players.md, rule 25), sent with every state
    /// and outside the revision: a new code reaches the screens without « Publier ». A player without a shell ignores it.
    /// </summary>
    public string? SettingsCode { get; init; }

    /// <summary>
    /// The build of the web player the server serves now (players.md, rule 11 bis), outside the revision: a web player that runs another
    /// build reloads its page once, so a new player reaches the screens without touching them. Other players ignore it.
    /// </summary>
    public string? Build { get; init; }

    /// <summary>
    /// The language of the organization's screens, « fr » or « en » (players.md, rule 13; organisations.md, rule 4 ter), outside the revision:
    /// dates, times and the player's notes follow it whatever the device's language. A player that does not know it keeps the browser's.
    /// </summary>
    public string? Language { get; init; }

    /// <summary>
    /// In a synchronized zone (players.md, rules 28 to 30; ADR 0026): the loop is counted from the same moment on every screen of
    /// the zone, on the server's clock, given in <see cref="ServerTime"/> (milliseconds since 1970, UTC). A player that does not know it
    /// plays on its own.
    /// </summary>
    public bool? Sync { get; init; }

    /// <summary>
    /// Whether the player flips everything it shows left to right (<see cref="MirrorX"/>) or top to bottom (<see cref="MirrorY"/>),
    /// in the frame of the picture, before its quarter turn (ecrans.md, rule 16 bis; players.md, rule 16 bis); absent when not.
    /// A player that does not know them shows the picture as it is.
    /// </summary>
    public bool? MirrorX { get; init; }

    public bool? MirrorY { get; init; }

    public long? ServerTime { get; init; }

    /// <summary>
    /// A scene split in 2 or 3 parts (scenes.md, rule 15; ADR 0027), the first one first: each part plays its own loop. <see cref="Images"/> is
    /// then the loop of the first part, what a player that does not know parts shows on the whole screen.
    /// </summary>
    public IReadOnlyList<PlayerPart>? Parts { get; init; }

    /// <summary>With <see cref="Parts"/>: « columns » (side by side, landscape) or « rows » (one above the other, portrait).</summary>
    public string? Split { get; init; }

    /// <summary>
    /// The organization is suspended (facturation.md, rule 4; ADR 0033): the player shows « Compte suspendu » in place of the content, with
    /// no widget. A player that does not know it shows its neutral screen, the loop being empty.
    /// </summary>
    public bool? Suspended { get; init; }

    /// <summary>
    /// Someone put the screen to sleep (ecrans.md, rule 53; ADR 0051): it shows nothing, whatever its slots, until the end given or a state
    /// without it. A player that does not know it goes on showing its content.
    /// </summary>
    public PlayerSleep? Sleep { get; init; }
}

/// <summary>A standby asked by hand: over at <paramref name="Until"/>, or when someone wakes the screen when it is null.</summary>
public sealed record PlayerSleep(DateTimeOffset? Until);

/// <summary>How far a device is, in percent, in taking all its files again (players.md, rule 46).</summary>
public sealed record PlayerRefresh(int Percent);

/// <summary>Why a device gives no image: « unsupported » (its app does not know how) or « failed ».</summary>
public sealed record PlayerNoCapture(string? Reason);

/// <summary>A part of a scene: its share of the screen (<paramref name="Weight"/> 1 or 2, counted against the others) and its loop.</summary>
public sealed record PlayerPart(int Weight, IReadOnlyList<PlayerImage> Images);

/// <summary>
/// An image, or a video when <paramref name="Video"/> is true, to show for <paramref name="DurationSeconds"/>;
/// its file is at <paramref name="Url"/>, with the token. A video is an MP4 (H.264). How it is shown (applications.md,
/// rules 4 to 8): <paramref name="Fit"/> « whole » or « fill »; <paramref name="Background"/> around a whole one, « blur »,
/// « black » or « #RRGGBB »; <paramref name="FocusX"/> and <paramref name="FocusY"/> the point kept when filling, in percent;
/// <paramref name="Motion"/> « none », « zoom-in » or « zoom-out » for an image; for a video, the extract from
/// <paramref name="Start"/> to <paramref name="End"/> seconds (null: its end), played again until the duration ends, and
/// <paramref name="Volume"/> (0: without sound, up to 100). Shown only from <paramref name="From"/> to <paramref name="To"/>,
/// both included, on the device's date. A player that does not know these shows it whole, without sound, every day.
/// A composition (compositions.md, rule 27; ADR 0022) has an empty <paramref name="Url"/> and its page in <paramref name="Composition"/>
/// (JSON, each media of the page with its address in « src », the background's in « bgSrc »); <paramref name="Media"/> are these
/// addresses, kept to play without network. A player that does not know compositions skips them.
/// A slideshow (applications.md, rule 43) arrives as one entry per media, in order: <paramref name="Transition"/> says how each
/// comes in, « fade », « slide », « fade-black » or « none », and <paramref name="TransitionSpeed"/> how fast,
/// « slow », « normal » or « fast » (rule 39 bis; a player that does not know it plays every transition at its normal speed); entries with the same <paramref name="Shuffle"/> are one slideshow in random
/// order, mixed again at each lap of the loop. A player that does not know these fades from one to the next, in order.
/// A Flux RSS content (applications.md, rules 46 to 54; ADR 0024) has an empty <paramref name="Url"/> and its <paramref name="Feed"/>;
/// a player that does not know feeds skips it.
/// A scene played as a content (scenes.md, rule 18) has an empty <paramref name="Url"/> and its <see cref="Scene"/>; a player that does not
/// know scenes skips it.
/// A Météo content (applications.md, rules 71 to 75) has an empty <paramref name="Url"/> and its <see cref="Weather"/>; a player that does
/// not know it skips it.
/// A Google Sheets content (applications.md, rule 128) has an empty <paramref name="Url"/> and its <see cref="Table"/>; a player that does
/// not know it skips it.
/// A Google Docs content (applications.md, rule 129; ADR 0045) has an empty <paramref name="Url"/> and its <see cref="Document"/>, the
/// addresses of its pages being also in <paramref name="Media"/>; a player that does not know it skips it.
/// A Page HTML content (applications.md, rules 146 to 149; ADR 0053) has an empty <paramref name="Url"/> and its <see cref="Html"/>, the
/// address of its package being also in <paramref name="Media"/>; a player that does not know it skips it.
/// </summary>
public sealed record PlayerImage(
    string Url, int DurationSeconds, bool Video = false, string Fit = "whole", string Background = "blur", int FocusX = 50, int FocusY = 50,
    string Motion = "none", int Start = 0, int? End = null, int Volume = 0, DateOnly? From = null, DateOnly? To = null,
    string? Composition = null, IReadOnlyList<string>? Media = null, string Transition = "fade", string? Shuffle = null, PlayerFeed? Feed = null,
    string TransitionSpeed = "normal")
{
    /// <summary>A scene played for <see cref="DurationSeconds"/>: its parts, each playing its loop from its start.</summary>
    public PlayerScene? Scene { get; init; }

    /// <summary>A Météo content: where to ask the forecast of its place and how to show it.</summary>
    public PlayerWeatherShow? Weather { get; init; }

    /// <summary>A Google Sheets content: where to ask the values of its table and how to draw it.</summary>
    public PlayerTableShow? Table { get; init; }

    /// <summary>A Google Docs content: its pages and how to show them.</summary>
    public PlayerDocument? Document { get; init; }

    /// <summary>A Page HTML content: where its package is and how to show it.</summary>
    public PlayerHtmlPage? Html { get; init; }
}

/// <summary>
/// A web page written by the customer (ADR 0053): its package at <paramref name="Url"/>, with the token, never changes (<see cref="PlayerHtmlPackage"/>).
/// The player builds the page from it and shows it apart from everything else, without the token within its reach: in a browser, a frame with
/// scripts and nothing more allowed. With <paramref name="Reload"/> the page starts again each time the content comes. A page that gives no
/// sign for 5 seconds is skipped, and tried again a minute later.
/// </summary>
public sealed record PlayerHtmlPage(string Url, bool Reload);

/// <summary>The three codes of a page and its files by path; <see cref="PlayerHtmlFile.Data"/> is in base 64.</summary>
public sealed record PlayerHtmlPackage(string Html, string Css, string Js, IReadOnlyDictionary<string, PlayerHtmlFile> Files);

public sealed record PlayerHtmlFile(string Type, string Data);

/// <summary>
/// How a Google Docs content shows its document (applications.md, rule 129): <paramref name="Layout"/> « scroll » (the page as wide as the
/// screen, from the start to the end of the document while the content lasts, still for a moment at each end), « two » (two whole pages, one
/// above the other on a portrait screen) or « one », each view for <paramref name="SecondsPerView"/>; <paramref name="Background"/>
/// (« #RRGGBB ») around the pages.
/// </summary>
public sealed record PlayerDocument(IReadOnlyList<PlayerDocumentPage> Pages, string Layout, int SecondsPerView, string Background);

/// <summary>
/// A page of a document: its image at <paramref name="Url"/>, with the token, its height for a width of 1, and the part of it to show, in
/// shares of the page.
/// </summary>
public sealed record PlayerDocumentPage(string Url, double Ratio, double Left, double Top, double Right, double Bottom);

/// <summary>
/// How a Google Sheets content shows its table (applications.md, rule 128): the values are at <paramref name="Url"/>, with the token, asked
/// again without « Publier »; <paramref name="Title"/> above; the first row gives the titles of the columns with <paramref name="Header"/>;
/// pages of <paramref name="RowsPerPage"/> rows, titles not counted and repeated, each for <paramref name="SecondsPerPage"/>; the time of the
/// reading shown or not; <paramref name="Look"/> « dark », « light », « color » or « sheet » (the colours of the cells). No row to show: the
/// content is skipped.
/// </summary>
public sealed record PlayerTableShow(string Url, string Title, bool Header, int RowsPerPage, int SecondsPerPage, bool Time, string Look);

/// <summary>The values of a table, titles included, and when they were read.</summary>
public sealed record PlayerTable(DateTimeOffset ReadAt, IReadOnlyList<IReadOnlyList<PlayerCell>> Rows);

/// <summary>
/// A cell: its text as shown in the sheet, its background and its ink (« #RRGGBB », null for none), bold or not, and
/// <paramref name="Align"/> « center » or « right », null for the left.
/// </summary>
public sealed record PlayerCell(string Text, string? Back, string? Ink, bool Bold, string? Align);

/// <summary>
/// How a Météo content shows the weather (applications.md, rules 72 to 75): <paramref name="Url"/> gives the forecast of the place, with the
/// token, every 30 minutes, as for a weather widget; <paramref name="Place"/> is its name on the screen; <paramref name="Presentation"/>
/// « today » or « days » (and the next 4 days); the wind, the rain, the humidity and the time of the reading shown or not;
/// <paramref name="Unit"/> « c » or « f »; <paramref name="Look"/> « dark », « light » or « color ».
/// </summary>
public sealed record PlayerWeatherShow(
    string Url, string Place, string Presentation, bool Wind, bool Rain, bool Humidity, bool Time, string Unit, string Look);

/// <summary>
/// A scene in the middle of a playlist (scenes.md, rule 18): <paramref name="Split"/> « columns » or « rows », as the screen stands, and its
/// parts, one for a full scene; only the first has sound.
/// </summary>
public sealed record PlayerScene(string Split, IReadOnlyList<PlayerPart> Parts);

/// <summary>
/// A feed shown full screen (applications.md, rules 53 and 54): its articles are at <paramref name="Url"/>, with the token, asked again every
/// 15 minutes without « Publier » (rule 51). <paramref name="Presentation"/> « article », « list » or « cover »; the <paramref name="Articles"/>
/// most recent, each for <paramref name="SecondsPerArticle"/>; what each shows; a QR code to the article; <paramref name="Look"/> « dark »,
/// « light » or « color ». No article, never: the content is skipped (rule 52).
/// </summary>
public sealed record PlayerFeed(
    string Url, string Presentation, int Articles, int SecondsPerArticle, bool Image, bool Summary, bool Date, bool Source, bool Qr, string Look);

/// <summary>
/// Where to download a media (ADR 0041): a signed address in the object store, valid one hour, to read without the token; null to read it
/// from « /media/{id} » with the token.
/// </summary>
public sealed record PlayerMediaLink(string? Url);

/// <summary>The articles of a feed, the most recent first, and its <paramref name="Title"/>, the source of every article.</summary>
public sealed record PlayerNews(string Title, IReadOnlyList<PlayerArticle> Articles);

/// <summary>
/// An article: its title, its summary as plain text, its date (shown relative by the player), its link (for the QR code), and the address
/// of its image, with the token, if it has one.
/// </summary>
public sealed record PlayerArticle(string Title, string Summary, DateTimeOffset? Date, string? Link, string? Image);

/// <summary>
/// A schedule slot: its images on the <paramref name="Days"/> (bit 0 Monday to bit 6 Sunday), from <paramref name="Start"/> to
/// <paramref name="End"/> minutes after midnight (0 and 1440: all day; an end before the start goes past midnight, into the
/// next day), on the days from <paramref name="From"/> to <paramref name="To"/>, both included, counted on the day the slot starts.
/// A <paramref name="Sleep"/> slot has no images: the screen shows nothing and gives a sign of life every
/// 5 minutes, the page /player saying how long (ecrans.md, rule 44; ADR 0021).
/// </summary>
public sealed record PlayerSlot(int Days, int Start, int End, DateOnly? From, DateOnly? To, IReadOnlyList<PlayerImage> Images, bool Sleep = false)
{
    /// <summary>A programmed scene split in parts, as <see cref="PlayerState.Parts"/>; <see cref="Images"/> is then its first part.</summary>
    public IReadOnlyList<PlayerPart>? Parts { get; init; }

    /// <summary>With <see cref="Parts"/>, how they are laid, as <see cref="PlayerState.Split"/>.</summary>
    public string? Split { get; init; }

    /// <summary>
    /// The widgets during the slot when they are not those of the state: the scene's when the slot shows a scene, the screen's own when it
    /// shows a playlist while the state shows a scene (scenes.md, rule 11). Null: those of the state.
    /// </summary>
    public IReadOnlyList<PlayerWidget>? Widgets { get; init; }
}

/// <summary>
/// A widget (applications.md, rules 22 to 27 and 78 to 82): <paramref name="Kind"/> « clock », « ticker », « message », « countdown »,
/// « qrcode », « weather » or « rss »; <paramref name="Place"/>
/// « top-left », « top-right », « bottom-left », « bottom-right », « band-top » or « band-bottom »; <paramref name="Size"/> « small »,
/// « medium » or « large »; <paramref name="Look"/> « dark », « light » or « color ». A clock has its <paramref name="Face"/> (« digital »,
/// « analog »), its <paramref name="Date"/> (« none », « short », « long ») and <paramref name="Hour24"/>; a ticker or a message its
/// <paramref name="Text"/> (a blank line between two messages of a ticker), a ticker its <paramref name="Label"/> and <paramref name="Speed"/>
/// (« slow », « normal », « fast »). A clock or a message in a band has its <paramref name="Align"/> (« left », « center », « right »);
/// none means « left ».
/// </summary>
public sealed record PlayerWidget(
    string Kind, string Place, string Size, string Look, string? Face = null, string? Date = null, bool Hour24 = true, string? Text = null,
    string? Label = null, string? Speed = null, string? Align = null)
{
    /// <summary>For a feed (« rss »): where to ask its articles, as for a Flux RSS content (applications.md, rules 58 and 59).</summary>
    public string? Feed { get; init; }

    /// <summary>For a feed: how many of its latest titles run, 1 to 20.</summary>
    public int? Count { get; init; }

    /// <summary>For a feed: « dot », « dash » or « bar » between two titles.</summary>
    public string? Separator { get; init; }

    /// <summary>For a feed: whether each title shows the time of its article.</summary>
    public bool? Time { get; init; }

    /// <summary>
    /// For the weather (« weather »): where to ask the forecast of its place, with the token, every 30 minutes (applications.md, rules 66 to
    /// 69); its name on the screen is <see cref="PlayerWidget.Label"/>.
    /// </summary>
    public string? Weather { get; init; }

    /// <summary>For the weather: « now » (the sky and the temperature) or « days » (and the next 3 days).</summary>
    public string? Show { get; init; }

    /// <summary>For the weather: whether the lowest and highest temperatures of the day show.</summary>
    public bool? MinMax { get; init; }

    /// <summary>For the weather: whether the wind shows.</summary>
    public bool? Wind { get; init; }

    /// <summary>For the weather: « c » (°C and km/h) or « f » (°F and mph).</summary>
    public string? Unit { get; init; }

    /// <summary>For a QR code (« qrcode »): the http or https link it opens (applications.md, rule 80); its text under it is <see cref="PlayerWidget.Text"/>.</summary>
    public string? Link { get; init; }

    /// <summary>
    /// For a countdown (« countdown »): the moment it counts to, « 2027-03-01T09:00 » at the company's time (applications.md, rules 81 and
    /// 82); its title is <see cref="PlayerWidget.Text"/>.
    /// </summary>
    public string? At { get; init; }

    /// <summary>For a countdown: « dhm » (days, hours, minutes), « days » (« J-12 ») or « dhms » (and the seconds).</summary>
    public string? Display { get; init; }

    /// <summary>For a countdown: after the date, « hide » or « text » (<see cref="Done"/> until midnight of that day, then hidden).</summary>
    public string? After { get; init; }

    /// <summary>For a countdown whose <see cref="After"/> is « text »: what it shows after the date.</summary>
    public string? Done { get; init; }
}

/// <summary>
/// The forecast of a place (applications.md, rules 68 to 70): the hours in UTC from the current one, each with the temperature in °C, the
/// sky (« clear », « partly », « cloudy », « fog », « rain », « sleet », « snow », « storm »), night or day, the wind in
/// km/h, the rain of the hour in mm and the humidity in %; then the days at the company's time. The player takes the hour that holds the present moment, even without network.
/// </summary>
public sealed record PlayerWeather(DateTimeOffset ReadAt, IReadOnlyList<PlayerWeatherHour> Hours, IReadOnlyList<PlayerWeatherDay> Days);

public sealed record PlayerWeatherHour(DateTimeOffset At, double Temperature, string Sky, bool Night, double Wind, double Rain = 0, double Humidity = 0);

/// <summary>A day: its date (« 2026-12-11 »), lowest and highest temperatures in °C, its sky.</summary>
public sealed record PlayerWeatherDay(string Date, double Min, double Max, string Sky);

/// <summary>
/// Sign of life: the player's type (web, Android TV…) and version, and the revision it shows. <paramref name="System"/> is that of the device,
/// such as « Android 14 »; <paramref name="Update"/> how it can update its player when asked: « auto », « confirm » (someone must touch
/// « Install » on the device), « setup » (a permission is missing), « store » (Google Play does it), or null when it does not know how.
/// </summary>
public sealed record PlayerHeartbeat(string? Type, string? Version, string? Revision, string? System = null, string? Update = null)
{
    /// <summary>The packages of the pages (« /pages/{id} ») that could not be shown the last time they came; empty when all went well.</summary>
    public IReadOnlyList<Guid>? BlockedPages { get; init; }
}

/// <summary>
/// Where the update of the player stands: « downloading » with its <paramref name="Percent"/>, « installing », « confirm » (the question is on the
/// device) or « failed » with its <paramref name="Reason"/>, « download », « install », « refused » or « unsupported ».
/// </summary>
public sealed record PlayerUpdateNews(string State, int Percent = 0, string? Reason = null);

/// <summary>The delays of the player, in seconds; shorter in the tests.</summary>
public sealed class PlayerOptions
{
    public int PairingPollSeconds { get; set; } = 3;

    public int HeartbeatSeconds { get; set; } = 30;

    public int SleepHeartbeatSeconds { get; set; } = 300;

    public int StatePollSeconds { get; set; } = 60;

    public int OfflineAfterSeconds { get; set; } = 60;

    public int KeepAliveSeconds { get; set; } = 25;
}
