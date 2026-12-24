using Linkivi.Modularity;

namespace Linkivi.Screens.Updates;

/// <summary>Where the update of a player stands (ecrans.md, rule 66).</summary>
public enum UpdateState
{
    /// <summary>Its turn comes after the screens before it.</summary>
    Waiting,

    /// <summary>The order left; the device has a minute to receive it.</summary>
    Sent,
    Downloading,

    /// <summary>The player starts again in the new version: its next sign of life says it.</summary>
    Installing,

    /// <summary>Android asks its question on the device (rule 67).</summary>
    ToConfirm,
    Done,
    Failed,

    /// <summary>Left as it was, since another screen before it failed.</summary>
    Stopped,
}

/// <summary>Why an update failed, as the pages say it.</summary>
public enum UpdateFailure
{
    /// <summary>The screen was no longer online when its turn came.</summary>
    Offline,

    /// <summary>Online, but it did not take the order within a minute.</summary>
    Silent,
    Download,
    Install,

    /// <summary>It said nothing any more, or did not come back in the new version.</summary>
    Lost,

    /// <summary>Someone answered no on the device.</summary>
    Refused,

    /// <summary>Nobody answered on the device.</summary>
    Unanswered,

    /// <summary>The device does not allow it, or its player does not know how.</summary>
    Unsupported,
}

/// <summary>The last update asked for a screen, one at most (rule 66; ADR 0052).</summary>
internal sealed class PlayerUpdate : IOrganizationOwned
{
    /// <summary>The updates still to end; a waiting one, or one on its way, makes the others wait (« lane »).</summary>
    public static readonly UpdateState[] Open = [UpdateState.Waiting, .. OnTheirWay, UpdateState.ToConfirm];

    public static UpdateState[] OnTheirWay => [UpdateState.Sent, UpdateState.Downloading, UpdateState.Installing];

    public Guid ScreenId { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>The updates asked together, or added while others go on: a failure stops those that wait.</summary>
    public Guid BatchId { get; set; }

    /// <summary>Its turn: by <see cref="AskedAt"/>, then by this.</summary>
    public int Rank { get; set; }

    public UpdateState State { get; set; }

    public UpdateFailure? Failure { get; set; }

    /// <summary>The version to install.</summary>
    public required string Version { get; set; }

    /// <summary>How much is downloaded, from 0 to 100.</summary>
    public int Percent { get; set; }

    /// <summary>The order sent to the device, once its turn came.</summary>
    public Guid? CommandId { get; set; }

    public DateTimeOffset AskedAt { get; set; }

    public Guid AskedBy { get; set; }

    /// <summary>The last news of it.</summary>
    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>Shown in the panel of who asked, until they close it.</summary>
    public bool Followed { get; set; }

    /// <summary>PostgreSQL's xmin: the queue and the device change it at once.</summary>
    public uint RowVersion { get; set; }

    public void Fail(UpdateFailure why, DateTimeOffset now) => (State, Failure, ChangedAt) = (UpdateState.Failed, why, now);
}
