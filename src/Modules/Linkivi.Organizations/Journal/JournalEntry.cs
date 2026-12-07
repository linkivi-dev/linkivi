using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations.Journal;

/// <summary>What the journal records (spec organisations.md, rule 23; accueil.md, rule 11: the actions named as <see cref="ActivityKind"/>).</summary>
internal enum JournalAction
{
    Invited,
    InvitationAccepted,
    MemberChanged,
    MemberDeactivated,
    MemberReactivated,
    MemberRemoved,
    OwnershipTransferred,
    ZoneCreated,
    ZoneRenamed,
    ZoneDeleted,
    MediaImported,
    MediaRetouched,
    MediaDeleted,
    PlaylistCreated,
    PlaylistChanged,
    PlaylistDeleted,
    ScreenConnected,
    ScreensPublished,
    PublicationScheduled,
    PublicationMoved,
    PublicationCancelled,
    ScheduledPublished,
    PublicationFailed,
    ScreenDeviceReplaced,
}

/// <summary>Zones as they were named at the time: a zone deleted later keeps its name here.</summary>
internal sealed record JournalScope(bool AllZones, IReadOnlyList<string> Zones)
{
    public static bool Same(JournalScope a, JournalScope b) =>
        a.AllZones == b.AllZones && a.Zones.SequenceEqual(b.Zones, StringComparer.Ordinal);
}

/// <summary>What a line shows beyond who did what to whom. Only the fields of its action are set.</summary>
internal sealed record JournalDetails
{
    public string? Email { get; init; }

    public MemberRole? Role { get; init; }

    public MemberRole? RoleBefore { get; init; }

    public JournalScope? Scope { get; init; }

    public JournalScope? ScopeBefore { get; init; }

    /// <summary>The zone's name, or its former name for a rename; the name of a removed member, whose account is deleted.</summary>
    public string? Name { get; init; }

    public string? NewName { get; init; }

    /// <summary>Members who lost a deleted zone.</summary>
    public IReadOnlyList<Guid>? Accounts { get; init; }

    /// <summary>The list, media or screen an activity line is about.</summary>
    public Guid? Subject { get; init; }

    /// <summary>The media shown as thumbnails, the latest first.</summary>
    public IReadOnlyList<Guid>? Media { get; init; }

    /// <summary>The zones of the screens connected or published.</summary>
    public IReadOnlyList<Guid>? ZoneIds { get; init; }

    /// <summary>How many media were imported or screens published.</summary>
    public int? Count { get; init; }

    /// <summary>The moment a publication is scheduled for.</summary>
    public DateTimeOffset? When { get; init; }
}

/// <summary>One line of the journal, kept twelve months.</summary>
internal sealed class JournalEntry : IOrganizationOwned
{
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(365);

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public DateTimeOffset At { get; set; }

    /// <summary>The account that acted.</summary>
    public Guid ActorId { get; set; }

    public JournalAction Action { get; set; }

    /// <summary>The member's account the action was about, if any.</summary>
    public Guid? TargetId { get; set; }

    public JournalDetails Details { get; set; } = new();
}
