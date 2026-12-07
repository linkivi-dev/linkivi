namespace Linkivi.Organizations.Contracts;

/// <summary>What the other modules write to the journal of the organization (spec accueil.md, rule 11).</summary>
public enum ActivityKind
{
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

/// <summary>
/// One thing done by the signed-in person. <paramref name="Name"/> is the name of what it is about (the first
/// media of an import, the list, the screen); <paramref name="Subject"/> its id; <paramref name="Media"/> the media
/// to show as thumbnails; <paramref name="Zones"/> the zones of the screens concerned; <paramref name="Count"/> how
/// many media or screens; <paramref name="When"/> the moment a publication is scheduled for; <paramref name="Actor"/> the
/// account the line is written for when nobody is signed in (a scheduled publication whose author no longer exists).
/// </summary>
public sealed record Activity(
    ActivityKind Kind, string Name, Guid? Subject = null, IReadOnlyList<Guid>? Media = null, IReadOnlyList<Guid>? Zones = null, int Count = 1,
    DateTimeOffset? When = null, Guid? Actor = null);

/// <summary>A line of recent activity as the home page shows it; <paramref name="ActorName"/> is null for a deleted account.</summary>
public sealed record ActivityLine(
    DateTimeOffset At, Guid ActorId, string? ActorName, ActivityKind Kind, string Name, Guid? Subject, int Count, IReadOnlyList<Guid> Media,
    DateTimeOffset? When = null);

/// <summary>The journal of the organization as the other modules and the home page use it.</summary>
public interface IActivityJournal
{
    /// <summary>
    /// Adds a line by the signed-in person, or by <see cref="Activity.Actor"/> when nobody is; does nothing without an
    /// organization or an actor. Imports, and changes of one list, by
    /// the same person within <see cref="MergedWithin"/> make one line (rule 12).
    /// </summary>
    Task RecordAsync(Activity activity, CancellationToken cancellationToken = default);

    /// <summary>
    /// The latest lines about media, lists and screens the person may see: those about screens only when one of
    /// them is in their zones (rule 13, « Droits »).
    /// </summary>
    Task<IReadOnlyList<ActivityLine>> RecentAsync(int count, CancellationToken cancellationToken = default);

    public static readonly TimeSpan MergedWithin = TimeSpan.FromMinutes(15);
}
