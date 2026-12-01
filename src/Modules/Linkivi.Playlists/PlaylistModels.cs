using Linkivi.Playlists.Contracts;

namespace Linkivi.Playlists;

public enum PlaylistState
{
    NeverPublished,
    ToPublish,
    Published,
}

internal enum PlaylistOutcome
{
    Done,
    NotFound,
    Changed,
    NameMissing,
    NameTooLong,
    DurationInvalid,
    NothingChosen,
    Empty,
    NothingToPublish,
    OutOfScope,
    InUse,
}

/// <summary>A playlist on the Playlists page (rule 5): the media of its first four images make the mosaic.</summary>
public sealed record PlaylistCard(Guid Id, string Name, int Contents, int LoopSeconds, int Screens, PlaylistState State, IReadOnlyList<Guid> Mosaic);

/// <summary>A content of the draft, with the moment it starts in the loop and the media it shows (for a video, its length in seconds).</summary>
public sealed record ContentView(Guid Id, string Application, int DurationSeconds, int StartsAt, Guid? MediaId, string Name, int Width, int Height, double? MediaSeconds = null);

public sealed record PlaylistView(
    Guid Id, string Name, uint Version, PlaylistState State, DateTimeOffset? PublishedAt, IReadOnlyList<ContentView> Contents, IReadOnlyList<PlaylistScreen> Screens)
{
    public int LoopSeconds => Contents.Sum(c => c.DurationSeconds);
}
