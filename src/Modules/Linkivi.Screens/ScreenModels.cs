using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens;

/// <summary>Online, updating (online but not yet showing the last revision) or offline (rules 7 and 13).</summary>
public enum ScreenState
{
    Online,
    Updating,
    Offline,
    Asleep,
}

/// <summary>The shape of the screen once installed (rule 15).</summary>
public enum ScreenOrientation
{
    Landscape,
    Portrait,
}

/// <summary>Which way the player turns a portrait picture when its device sends a landscape one (rule 16).</summary>
public enum ScreenRotation
{
    Clockwise,
    CounterClockwise,
}

/// <summary>
/// The format of a screen: its orientation, the turn of a portrait one, and whether its picture is flipped left to right
/// (<paramref name="MirrorX"/>) or top to bottom (<paramref name="MirrorY"/>) (ecrans.md, rule 16 bis).
/// </summary>
public sealed record ScreenShape(ScreenOrientation Orientation, ScreenRotation Rotation, bool MirrorX = false, bool MirrorY = false)
{
    public static readonly ScreenShape Landscape = new(ScreenOrientation.Landscape, ScreenRotation.Clockwise);

    public bool IsPortrait => Orientation == ScreenOrientation.Portrait;

    /// <summary>Degrees, clockwise, the player turns its picture: 0 for a landscape screen, 90 or 270 for a portrait one.</summary>
    public int Degrees => !IsPortrait ? 0 : Rotation == ScreenRotation.Clockwise ? 90 : 270;

    /// <summary>Whether the device shows something else than <paramref name="other"/>: the orientation, the turn or a flip.</summary>
    public bool LooksOtherThan(ScreenShape other) =>
        Orientation != other.Orientation || Degrees != other.Degrees || MirrorX != other.MirrorX || MirrorY != other.MirrorY;
}

internal enum ScreenOutcome
{
    Done,
    NotFound,
    Changed,
    NameMissing,
    NameTooLong,
    CodeInvalid,
    TooManyCodes,
    ZoneRefused,
    PlaylistRefused,
    NothingToPublish,
    OutOfScope,
    NotAllowed,
    MomentMissing,
    TooSoon,
    TooLate,
    WidgetTextMissing,
    WidgetTextTooLong,
    WidgetLabelTooLong,
    WidgetPlaceTaken,
    WidgetNoRoom,
    WidgetRefused,
    WidgetAddressInvalid,
    WidgetNotAFeed,

    /// <summary>A weather widget without a place (applications.md, rule 65).</summary>
    WidgetPlaceMissing,
    WidgetCountInvalid,

    /// <summary>A QR code widget without a link it can open (applications.md, rule 80).</summary>
    WidgetLinkInvalid,

    /// <summary>A countdown widget without its date and time (applications.md, rule 81).</summary>
    WidgetDateMissing,

    /// <summary>A layout or a format that does not exist (scenes.md, rule 5).</summary>
    LayoutRefused,

    /// <summary>The scene is gone (scenes.md, rule 10).</summary>
    SceneRefused,

    /// <summary>A part would play a playlist that holds a scene (scenes.md, rule 7 ter).</summary>
    SceneLoop,

    /// <summary>The scene and the screen differ in format (scenes.md, rules 10, 12 and 13).</summary>
    SceneFormat,

    /// <summary>The scene is shown, programmed or in a playlist (scenes.md, rules 12 and 16).</summary>
    InUse,

    /// <summary>Driving the screens is not in the offer (rule 61).</summary>
    NotOffered,

    /// <summary>No screen aimed at is online (rule 59).</summary>
    Offline,

    /// <summary>« Réveiller » on screens that do not sleep.</summary>
    NotAsleep,

    /// <summary>Changes wait: « Forcer publier » tells them first (rule 57).</summary>
    ToConfirm,
}

/// <summary>What the device said last: never anything while <see cref="LastSeenAt"/> is null.</summary>
public sealed record DeviceView(DateTimeOffset? LastSeenAt, string? PlayerType, string? PlayerVersion);

/// <summary>
/// A screen on the Screens page (rule 8, decision 3): <paramref name="PreviewMediaId"/> is the first image or video of its playlist;
/// <paramref name="ScheduledAt"/> the moment of the publication it waits for (rule 23); <paramref name="Held"/> when its playlist
/// to send goes out with a scheduled screen (rule 25).
/// </summary>
public sealed record ScreenRow(
    Guid Id, string Name, ScreenState State, DeviceView Device, string? PlaylistName, ScreenShape Shape, Guid? PreviewMediaId, bool IsPending,
    DateTimeOffset? ScheduledAt = null, bool Held = false)
{
    /// <summary>The playlist chosen and the one published, for the filter reached from a playlist's usage bubble (listes.md, rule 17).</summary>
    public IReadOnlyList<Guid> PlaylistIds { get; init; } = [];

    /// <summary>What it shows now and next when it has schedules (ecrans.md, rule 37).</summary>
    public Schedules.ScheduleNow? Agenda { get; init; }

    /// <summary>The standby someone asked by hand (rule 53).</summary>
    public Remote.HandSleep? Sleep { get; init; }

    /// <summary>The scene it shows instead of a playlist (scenes.md, rule 10).</summary>
    public string? SceneName { get; init; }

    /// <summary>Waits for « Publier » and no publication is scheduled for it.</summary>
    public bool Waits => IsPending && ScheduledAt is null;

    /// <summary>What « Publier maintenant » sends now: waiting, and not held by a scheduled screen (rule 25).</summary>
    public bool Goes => Waits && !Held;
}

public sealed record ZoneGroup(ZoneSummary Zone, IReadOnlyList<ScreenRow> Screens);

/// <summary>The screens the person sees, by zone, the default zone first.</summary>
public sealed record ScreenListing(IReadOnlyList<ZoneGroup> Groups)
{
    /// <summary>Whether « Publier » has something to do for the person (rules 17 and 25), searched screens aside.</summary>
    public bool HasPending { get; init; }

    public IEnumerable<ScreenRow> All => Groups.SelectMany(g => g.Screens);

    public int Count(ScreenState state) => All.Count(s => s.State == state);
}

/// <summary>A screen in its window (decision 4).</summary>
public sealed record ScreenDetails(
    Guid Id, string Name, Guid ZoneId, Guid? PlaylistId, string? PlaylistName, ScreenState State, DeviceView Device,
    DateTimeOffset PairedAt, string PairedBy, Guid? PreviewMediaId, ScreenShape Shape, bool IsPending, uint Version)
{
    /// <summary>The contents of its playlist as they would be published now, played in turn in the preview (rule 9 bis).</summary>
    public IReadOnlyList<PublishedContent> Preview { get; init; } = [];

    /// <summary>The contents of the playlist it shows now, as published: what a new device shows at once (rule 10 ter).</summary>
    public IReadOnlyList<PublishedContent> Shown { get; init; } = [];

    /// <summary>Today on the screen, change by change, from its published agenda (ecrans.md, rule 37).</summary>
    public IReadOnlyList<Schedules.AgendaChange> Today { get; init; } = [];

    /// <summary>How many active schedules aim at it.</summary>
    public int Schedules { get; init; }

    /// <summary>What it shows now and next, from its published agenda; null without schedules.</summary>
    public Schedules.ScheduleNow? Agenda { get; init; }

    /// <summary>The standby someone asked by hand (rule 53).</summary>
    public Remote.HandSleep? Sleep { get; init; }

    /// <summary>The scene it shows instead of a playlist, as its preview draws it (scenes.md, rule 10).</summary>
    public Scenes.ScenePreview? Scene { get; init; }
}

/// <summary>A screen as the Screens page refreshes it while open (rule 8): state, last contact, device.</summary>
public sealed record ScreenLive(Guid Id, ScreenState State, DeviceView Device);

/// <summary>What a screen shows: a playlist, a scene, or neither (scenes.md, rule 10: never both).</summary>
public sealed record ScreenShow(Guid? Playlist, Guid? Scene)
{
    public static readonly ScreenShow Nothing = new(null, null);

    public static ScreenShow Of(Guid? playlist) => new(playlist, null);

    /// <summary>« scene:{id} » for a scene, a playlist's id otherwise, as the chooser of the window posts it.</summary>
    public static ScreenShow Parse(string? posted) =>
        posted?.StartsWith(ScenePrefix, StringComparison.Ordinal) == true
            ? Guid.TryParse(posted[ScenePrefix.Length..], out var scene) ? new(null, scene) : Nothing
            : Guid.TryParse(posted, out var playlist) ? new(playlist, null) : Nothing;

    public const string ScenePrefix = "scene:";
}

/// <summary>What a screen may be given: the zones the person sees, every playlist (decision 2).</summary>
public sealed record ScreenChoices(IReadOnlyList<ZoneSummary> Zones, IReadOnlyList<PlaylistSummary> Playlists)
{
    /// <summary>The scenes, while Scènes shows (scenes.md, rules 1 and 10).</summary>
    public IReadOnlyList<Scenes.SceneChoice> Scenes { get; init; } = [];
}

/// <summary>What « Programmer » changes on a screen, as its window lists it (rule 21).</summary>
public enum PlannedChange
{
    Playlist,
    PlaylistChanged,
    Format,
    Name,
}

/// <summary>A screen « Programmer » would take, with what changes on it; <paramref name="Playlist"/> is the playlist concerned.</summary>
public sealed record PlannedScreen(Guid Id, string Name, PlannedChange Change, string? Playlist, bool Portrait)
{
    internal static PlannedScreen Of(Screen screen, ScreenDirectory.Snapshot snapshot)
    {
        var playlist = snapshot.PlaylistOf(screen.PlaylistId);
        var change = screen.PlaylistId != screen.PublishedPlaylistId ? PlannedChange.Playlist
            : playlist?.ToPublish == true ? PlannedChange.PlaylistChanged
            : screen.Shape.LooksOtherThan(screen.PublishedShape) ? PlannedChange.Format
            : PlannedChange.Name;
        return new PlannedScreen(screen.Id, screen.Name, change, playlist?.Name, screen.Shape.IsPortrait);
    }
}

/// <summary>The screens « Programmer » would take; <paramref name="Outside"/> names a screen out of the person's zones that refuses it (rule 22).</summary>
public sealed record SchedulePlan(IReadOnlyList<PlannedScreen> Screens, string? Outside);

/// <summary>
/// A planned or failed publication the person sees (rules 23, 28 and 29): its screens by name, its author (null for
/// a deleted account), whether the person may move, cancel or send it now.
/// </summary>
public sealed record ScheduledPublicationView(
    Guid Id, DateTimeOffset At, PublicationState State, string? Author, IReadOnlyList<string> Screens, bool CanManage,
    PublicationFailure? Failure, string? Outside);
