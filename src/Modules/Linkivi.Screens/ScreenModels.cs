using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens;

/// <summary>Online, updating (online but not yet showing the last revision) or offline (rules 7 and 13).</summary>
public enum ScreenState
{
    Online,
    Updating,
    Offline,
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

/// <summary>The format of a screen: its orientation, and the turn of a portrait one.</summary>
public sealed record ScreenShape(ScreenOrientation Orientation, ScreenRotation Rotation)
{
    public static readonly ScreenShape Landscape = new(ScreenOrientation.Landscape, ScreenRotation.Clockwise);

    public bool IsPortrait => Orientation == ScreenOrientation.Portrait;

    /// <summary>Degrees, clockwise, the player turns its picture: 0 for a landscape screen, 90 or 270 for a portrait one.</summary>
    public int Degrees => !IsPortrait ? 0 : Rotation == ScreenRotation.Clockwise ? 90 : 270;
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
}

/// <summary>What the device said last: never anything while <see cref="LastSeenAt"/> is null.</summary>
public sealed record DeviceView(DateTimeOffset? LastSeenAt, string? PlayerType, string? PlayerVersion);

/// <summary>A screen on the Screens page (rule 8, decision 3): <paramref name="PreviewMediaId"/> is the first image or video of its playlist.</summary>
public sealed record ScreenRow(
    Guid Id, string Name, ScreenState State, DeviceView Device, string? PlaylistName, ScreenShape Shape, Guid? PreviewMediaId, bool IsPending);

public sealed record ZoneGroup(ZoneSummary Zone, IReadOnlyList<ScreenRow> Screens);

/// <summary>The screens the person sees, by zone, the default zone first.</summary>
public sealed record ScreenListing(IReadOnlyList<ZoneGroup> Groups)
{
    /// <summary>Whether « Publier » has something to do for the person (rule 17), searched screens aside.</summary>
    public bool HasPending { get; init; }

    public IEnumerable<ScreenRow> All => Groups.SelectMany(g => g.Screens);

    public int Count(ScreenState state) => All.Count(s => s.State == state);
}

/// <summary>A screen in its window (decision 4).</summary>
public sealed record ScreenDetails(
    Guid Id, string Name, Guid ZoneId, Guid? PlaylistId, string? PlaylistName, ScreenState State, DeviceView Device,
    DateTimeOffset PairedAt, string PairedBy, Guid? PreviewMediaId, ScreenShape Shape, bool IsPending, uint Version);

/// <summary>A screen as the Screens page refreshes it while open (rule 8): state, last contact, device.</summary>
public sealed record ScreenLive(Guid Id, ScreenState State, DeviceView Device);

/// <summary>What a screen may be given: the zones the person sees, every playlist (decision 2).</summary>
public sealed record ScreenChoices(IReadOnlyList<ZoneSummary> Zones, IReadOnlyList<PlaylistSummary> Playlists);
