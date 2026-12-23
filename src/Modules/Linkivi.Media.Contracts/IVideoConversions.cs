namespace Linkivi.Media.Contracts;

public enum ConversionState
{
    Running,

    /// <summary>Under way, but it has not moved for <see cref="IVideoConversions.StuckAfter"/>.</summary>
    Stuck,
    Waiting,
    Failed,
}

public enum ConversionFailure
{
    Broken,
    Stuck,
    Cancelled,
    Interrupted,
}

/// <summary>
/// A video being converted, waiting, or failed in the last days (administration.md, rule 30). Never its name, which may be confidential.
/// <paramref name="Since"/>: the last time it moved, since when it waits, or when it failed. <paramref name="Left"/>: the time left, once it
/// can be told. <paramref name="CanRelaunch"/>: its source is still on the server.
/// </summary>
public sealed record VideoConversion(
    Guid Id, Guid OrganizationId, double Seconds, long Bytes, ConversionState State, int Progress, DateTimeOffset Since,
    TimeSpan? Left, ConversionFailure? Failure, bool CanRelaunch);

/// <summary>
/// The conversions of every organization, the running one first. The work folder: <paramref name="WorkBytes"/> in all, of which
/// <paramref name="ForgottenFiles"/> no longer serve any video. <paramref name="LibraryBytes"/>: the media kept on the server's disk.
/// </summary>
public sealed record ConversionOverview(IReadOnlyList<VideoConversion> Videos, long WorkBytes, int ForgottenFiles, long ForgottenBytes, long LibraryBytes);

/// <summary>
/// The conversions of videos across organizations, for the platform's console and its watch (administration.md, rules 30 and 31).
/// The callers check that the Linkivi team asks.
/// </summary>
public interface IVideoConversions
{
    /// <summary>A conversion that has not moved for this long is stuck.</summary>
    static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(15);

    /// <summary>Then it is set aside, and the next video starts.</summary>
    static readonly TimeSpan SetAsideAfter = TimeSpan.FromMinutes(30);

    /// <summary>The source of a failed video is kept this long.</summary>
    static readonly TimeSpan SourceKept = TimeSpan.FromDays(7);

    Task<ConversionOverview> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts a stuck or failed video again, at the end of the queue; false when it can no longer be.</summary>
    Task<bool> RelaunchAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Stops a video under way or waiting: failed, it may be started again; false when it is already over.</summary>
    Task<bool> CancelAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Deletes the forgotten files; how many bytes they took.</summary>
    Task<long> CleanAsync(CancellationToken cancellationToken = default);
}
