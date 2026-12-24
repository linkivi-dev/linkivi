using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Screens.Remote;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>Whether the « Publier » button and the mark of the Écrans menu show (spec ecrans.md, rules 17 and 18).</summary>
public interface IScreenPublication
{
    /// <summary>True when the person may publish and a screen of their zones has something waiting, scheduled screens aside.</summary>
    Task<bool> HasPendingAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// What a publication did: the screens published, the screen outside the person's zones that refused it
/// (rule 19), and the waiting screens left for a scheduled publication (rule 25).
/// </summary>
internal sealed record PublishResult(ScreenOutcome Outcome, int Published = 0, string? Outside = null, int Skipped = 0);

/// <summary>
/// « Publier » (rule 17): screens get their name, playlist and format, and the playlists they show are published;
/// the devices are told at once. Now for the waiting screens not scheduled (rule 25), or a scheduled publication
/// as a whole (rules 25 and 27).
/// </summary>
internal sealed class ScreenPublishing(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPlaylistPublisher publisher, ScreenSignals signals,
    IActivityJournal journal, IPreparingContents preparing) : IScreenPublication
{
    public async Task<bool> HasPendingAsync(CancellationToken cancellationToken = default)
    {
        if (!access.CanEdit)
        {
            return false;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return screens.Any(s => Waits(s, snapshot));
    }

    /// <summary>
    /// The waiting screens of the person's zones, scheduled ones aside, and those whose playlist to send is shown by a
    /// scheduled screen: it goes out at that moment (rule 25). Refused for an editor when a playlist to publish is also
    /// shown outside their zones (Outside names that screen).
    /// </summary>
    public async Task<PublishResult> PublishAsync(CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.ToListAsync(cancellationToken).ConfigureAwait(false);
        var held = Held(screens, snapshot);
        var waiting = screens.Where(s => Waits(s, snapshot)).ToList();
        var pending = waiting.Where(s => !IsHeld(s, snapshot, held)).ToList();
        if (pending.Count == 0)
        {
            return new(ScreenOutcome.NothingToPublish, Skipped: waiting.Count);
        }

        var result = await SendAsync(screens, pending, snapshot, null, ActivityKind.ScreensPublished, cancellationToken).ConfigureAwait(false);
        return result with { Skipped = waiting.Count - pending.Count };
    }

    /// <summary>The Canva designs still in preparation in the playlists « Publier » would send now (rule 20; applications.md, rule 102).</summary>
    public async Task<IReadOnlyList<PreparingContent>> PreparingAsync(CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var held = Held(screens, snapshot);
        var playlists = screens.Where(s => Waits(s, snapshot) && !IsHeld(s, snapshot, held)).SelectMany(snapshot.ToSend).ToHashSet();
        return await preparing.FindAsync(playlists, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// A scheduled publication as a whole: now, or at its moment when <paramref name="due"/> is given (NotFound if it was
    /// moved past it meanwhile). All or nothing: NotAllowed when the person cannot publish one of its screens (rules 26 to 28).
    /// </summary>
    public async Task<PublishResult> PublishScheduledAsync(Guid publicationId, DateTimeOffset? due, CancellationToken cancellationToken = default)
    {
        if (await db.Publications.SingleOrDefaultAsync(p => p.Id == publicationId, cancellationToken).ConfigureAwait(false) is not { State: PublicationState.Planned } publication
            || publication.At > due)
        {
            return new(ScreenOutcome.NotFound);
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.ToListAsync(cancellationToken).ConfigureAwait(false);
        var targets = screens.Where(s => s.ScheduledPublicationId == publicationId).ToList();
        if (!access.CanEdit || !targets.All(s => access.Sees(snapshot.ZoneOf(s))))
        {
            return new(ScreenOutcome.NotAllowed);
        }

        if (targets.Count == 0)
        {
            publication.State = PublicationState.Done;
            return await SaveAsync(cancellationToken).ConfigureAwait(false) ? new(ScreenOutcome.NothingToPublish) : new(ScreenOutcome.Changed);
        }

        var kind = due is not null ? ActivityKind.ScheduledPublished : ActivityKind.ScreensPublished;
        return await SendAsync(screens, targets, snapshot, publication, kind, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>« Forcer publier » (rule 57): these screens now, waiting or not, scheduled or not.</summary>
    public async Task<PublishResult> ForceAsync(IReadOnlySet<Guid> screenIds, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.ToListAsync(cancellationToken).ConfigureAwait(false);
        var targets = screens.Where(s => screenIds.Contains(s.Id) && access.Sees(snapshot.ZoneOf(s))).ToList();
        return targets.Count == 0
            ? new(ScreenOutcome.NotFound)
            : await SendAsync(screens, targets, snapshot, null, ActivityKind.ScreensPublished, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What <see cref="ForceAsync"/> would send with these screens, to be told first (rule 57).</summary>
    public async Task<PendingPublication> PendingAsync(IReadOnlyList<Screen> targets, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var playlists = targets.SelectMany(snapshot.ToSend).ToHashSet();
        var aimed = targets.Select(s => s.Id).ToHashSet();
        return new PendingPublication(
            targets.Select(s => (s.Name, Changes: ScreenChange.Of(s, snapshot))).Where(s => s.Changes.Count > 0).ToList(),
            screens.Where(s => !aimed.Contains(s.Id) && access.Sees(snapshot.ZoneOf(s)) && snapshot.Shows(s).Overlaps(playlists)).Select(s => s.Name)
                .Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
            await preparing.FindAsync(playlists, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>The state of the screens the person sees, for the Screens page refreshed while open (rule 8).</summary>
    public async Task<IReadOnlyList<ScreenLive>> LiveAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var contacts = await db.Contacts.AsNoTracking().ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        return screens.Where(s => access.Sees(snapshot.ZoneOf(s)))
            .Select(s =>
            {
                var contact = contacts.GetValueOrDefault(s.Id);
                return new ScreenLive(s.Id, snapshot.StateOf(s, contact), new DeviceView(contact?.LastSeenAt, contact?.PlayerType, contact?.PlayerVersion));
            })
            .ToList();
    }

    /// <summary>A screen of the person's zones that « Publier » would change and that no publication is scheduled for.</summary>
    private bool Waits(Screen screen, ScreenDirectory.Snapshot snapshot) =>
        screen.ScheduledPublicationId is null && access.Sees(snapshot.ZoneOf(screen)) && snapshot.IsPending(screen);

    /// <summary>The playlists shown by a scheduled screen, now or after its publication: they go out at that moment (rule 25).</summary>
    public static HashSet<Guid> Held(IEnumerable<Screen> screens, ScreenDirectory.Snapshot snapshot) =>
        screens.Where(s => s.ScheduledPublicationId is not null).SelectMany(snapshot.Shows).ToHashSet();

    /// <summary>A screen whose playlist to send is held by a scheduled screen: neither « Publier » nor another schedule takes it.</summary>
    public static bool IsHeld(Screen screen, ScreenDirectory.Snapshot snapshot, HashSet<Guid> held) =>
        snapshot.ToSend(screen).Overlaps(held);

    /// <summary>A screen outside the person's zones that shows one of these playlists (rule 19).</summary>
    public Screen? Outside(IEnumerable<Screen> screens, ScreenDirectory.Snapshot snapshot, HashSet<Guid> playlists) =>
        screens.FirstOrDefault(s => !access.Sees(snapshot.ZoneOf(s)) && snapshot.Shows(s).Overlaps(playlists));

    private async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private async Task<PublishResult> SendAsync(
        List<Screen> screens, List<Screen> targets, ScreenDirectory.Snapshot snapshot, ScheduledPublication? publication, ActivityKind kind,
        CancellationToken cancellationToken)
    {
        var playlists = targets.SelectMany(snapshot.ToSend).ToHashSet();
        if (Outside(screens, snapshot, playlists) is { } outside)
        {
            return new(ScreenOutcome.OutOfScope, Outside: outside.Name);
        }

        var before = screens.ToDictionary(s => s.Id, snapshot.RevisionOf);
        foreach (var screen in targets)
        {
            screen.Publish(snapshot.AgendaTextOf(screen), snapshot.WidgetsTextOf(screen), snapshot.SyncOf(screen), snapshot.ScenesTextOf(screen));
            screen.PublishedAt = snapshot.Now;
            screen.ScheduledPublicationId = null;
        }

        publication?.State = PublicationState.Done;
        var sent = targets.Select(s => s.Id).ToHashSet();
        var failed = await db.Publications.Where(p => p.State == PublicationState.Failed).ToListAsync(cancellationToken).ConfigureAwait(false);
        failed.Where(p => p.ScreenIds.Any(sent.Contains)).ToList().ForEach(p => p.State = PublicationState.Closed);
        if (!await SaveAsync(cancellationToken).ConfigureAwait(false))
        {
            return new(ScreenOutcome.Changed);
        }

        // The playlists are frozen once the screens are saved: a refused save leaves them waiting, still to publish.
        await publisher.PublishAsync(playlists, cancellationToken).ConfigureAwait(false);

        var after = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        foreach (var screen in screens)
        {
            if (after.RevisionOf(screen) is var revision && revision != before[screen.Id])
            {
                signals.Notify(screen.Id, revision);
            }
        }

        await journal.RecordAsync(
            new Activity(kind, targets[0].Name, publication?.Id, Zones: targets.Select(snapshot.ZoneOf).ToList(), Count: targets.Count),
            cancellationToken).ConfigureAwait(false);
        return new(ScreenOutcome.Done, targets.Count);
    }
}
