using Linkivi.Modularity;

namespace Linkivi.Screens;

/// <summary>Where a scheduled publication stands (spec ecrans.md, rules 23 to 28).</summary>
public enum PublicationState
{
    /// <summary>Waiting for its moment.</summary>
    Planned,
    Done,
    /// <summary>Nothing published at the moment; shown on the home page until a later publication succeeds.</summary>
    Failed,
    /// <summary>A failure a later publication made obsolete.</summary>
    Closed,
    Cancelled,
}

/// <summary>Why a scheduled publication failed (rule 28).</summary>
public enum PublicationFailure
{
    /// <summary>The author can no longer publish one of its screens: account gone or inactive, viewer, zones changed.</summary>
    NotAllowed,
    /// <summary>A playlist to send is also shown by a screen outside the author's zones (rule 19).</summary>
    OutOfScope,
}

/// <summary>
/// « Publier » at a later moment (rules 20 to 30, ADR 0017). Nothing is copied: the screens and their playlists
/// go out as they are at the moment. The screens waiting for it point to it; <see cref="ScreenIds"/> keeps them
/// for the journal and a failure.
/// </summary>
internal sealed class ScheduledPublication : IOrganizationOwned
{
    public static readonly TimeSpan Soonest = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan Latest = TimeSpan.FromDays(90);

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>To the minute.</summary>
    public DateTimeOffset At { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public PublicationState State { get; set; }

    public List<Guid> ScreenIds { get; set; } = [];

    public PublicationFailure? Failure { get; set; }

    /// <summary>The screen outside the author's zones, for <see cref="PublicationFailure.OutOfScope"/>.</summary>
    public string? Outside { get; set; }

    /// <summary>PostgreSQL's xmin: the moment arrives while someone moves or cancels it.</summary>
    public uint Version { get; set; }
}
