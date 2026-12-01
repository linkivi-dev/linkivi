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
}

/// <summary>What the device said last: never anything while <see cref="LastSeenAt"/> is null.</summary>
public sealed record DeviceView(DateTimeOffset? LastSeenAt, string? PlayerType, string? PlayerVersion);

/// <summary>A screen on the Screens page (rule 8).</summary>
public sealed record ScreenRow(Guid Id, string Name, ScreenState State, DeviceView Device, string? PlaylistName);

public sealed record ZoneGroup(ZoneSummary Zone, IReadOnlyList<ScreenRow> Screens);

/// <summary>The screens the person sees, by zone, the default zone first.</summary>
public sealed record ScreenListing(IReadOnlyList<ZoneGroup> Groups)
{
    public IEnumerable<ScreenRow> All => Groups.SelectMany(g => g.Screens);

    public int Count(ScreenState state) => All.Count(s => s.State == state);
}

/// <summary>A screen in its window (decision 4).</summary>
public sealed record ScreenDetails(
    Guid Id, string Name, Guid ZoneId, Guid? PlaylistId, string? PlaylistName, ScreenState State, DeviceView Device,
    DateTimeOffset PairedAt, string PairedBy, Guid? PreviewMediaId, uint Version);

/// <summary>What a screen may be given: the zones the person sees, the published playlists (decision 2).</summary>
public sealed record ScreenChoices(IReadOnlyList<ZoneSummary> Zones, IReadOnlyList<PublishedPlaylistSummary> Playlists);
