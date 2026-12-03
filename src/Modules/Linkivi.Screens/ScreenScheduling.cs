using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>
/// Scheduled publications (spec ecrans.md, rules 20 to 28): plan one for the waiting screens, move it, cancel it,
/// list those the person sees. Publishing it is <see cref="ScreenPublishing.PublishScheduledAsync"/>.
/// </summary>
internal sealed class ScreenScheduling(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IAccountDirectory accounts, IActivityJournal journal, TimeProvider clock)
{
    /// <summary>
    /// What « Programmer » would take: the waiting screens of the person's zones not scheduled yet, nor held by a scheduled
    /// screen that shows their playlist (rules 21 and 25). Outside names
    /// a screen out of the person's zones that shows a playlist to send: the publication is refused (rule 22).
    /// </summary>
    public async Task<SchedulePlan> PlanAsync(CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return Plan(screens, snapshot);
    }

    public async Task<(ScreenOutcome Outcome, ScheduledPublicationView? Publication)> ScheduleAsync(
        DateTimeOffset? at, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (Check(at) is var refused and not ScreenOutcome.Done)
        {
            return (refused, null);
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.ToListAsync(cancellationToken).ConfigureAwait(false);
        var plan = Plan(screens, snapshot);
        if (plan.Outside is not null)
        {
            return (ScreenOutcome.OutOfScope, null);
        }

        if (plan.Screens.Count == 0)
        {
            return (ScreenOutcome.NothingToPublish, null);
        }

        var taken = plan.Screens.Select(p => p.Id).ToHashSet();
        var publication = new ScheduledPublication
        {
            Id = Guid.CreateVersion7(),
            At = at!.Value,
            CreatedBy = access.AccountId,
            CreatedAt = clock.GetUtcNow(),
            State = PublicationState.Planned,
            ScreenIds = [.. taken],
        };
        db.Publications.Add(publication);
        var targets = screens.Where(s => taken.Contains(s.Id)).ToList();
        targets.ForEach(s => s.ScheduledPublicationId = publication.Id);
        if (!await SaveAsync(cancellationToken).ConfigureAwait(false))
        {
            return (ScreenOutcome.Changed, null);
        }

        await RecordAsync(ActivityKind.PublicationScheduled, publication, targets, snapshot, cancellationToken).ConfigureAwait(false);
        return (ScreenOutcome.Done, await FindAsync(publication.Id, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Another moment for a planned publication (rule 26).</summary>
    public async Task<ScreenOutcome> MoveAsync(Guid id, DateTimeOffset? at, CancellationToken cancellationToken = default)
    {
        var (publication, targets, snapshot) = await ManagedAsync(id, cancellationToken).ConfigureAwait(false);
        if (publication is null)
        {
            return ScreenOutcome.NotFound;
        }

        if (Check(at) is var refused and not ScreenOutcome.Done)
        {
            return refused;
        }

        publication.At = at!.Value;
        if (!await SaveAsync(cancellationToken).ConfigureAwait(false))
        {
            return ScreenOutcome.Changed;
        }

        await RecordAsync(ActivityKind.PublicationMoved, publication, targets, snapshot, cancellationToken).ConfigureAwait(false);
        return ScreenOutcome.Done;
    }

    /// <summary>The screens wait for « Publier » again (rule 26).</summary>
    public async Task<ScreenOutcome> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var (publication, targets, snapshot) = await ManagedAsync(id, cancellationToken).ConfigureAwait(false);
        if (publication is null)
        {
            return ScreenOutcome.NotFound;
        }

        publication.State = PublicationState.Cancelled;
        targets.ForEach(s => s.ScheduledPublicationId = null);
        if (!await SaveAsync(cancellationToken).ConfigureAwait(false))
        {
            return ScreenOutcome.Changed;
        }

        await RecordAsync(ActivityKind.PublicationCancelled, publication, targets, snapshot, cancellationToken).ConfigureAwait(false);
        return ScreenOutcome.Done;
    }

    /// <summary>
    /// The publication failed at its moment <paramref name="due"/> (rule 28): nothing was published, its screens wait for
    /// « Publier » again. Done by the background service; the journal line is the author's, even when they no longer exist.
    /// </summary>
    public async Task FailAsync(Guid id, PublicationFailure failure, string? outside, DateTimeOffset due, CancellationToken cancellationToken = default)
    {
        if (await db.Publications.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { State: PublicationState.Planned } publication
            || publication.At > due)
        {
            return;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var targets = await db.Screens.Where(s => s.ScheduledPublicationId == id).ToListAsync(cancellationToken).ConfigureAwait(false);
        (publication.State, publication.Failure, publication.Outside) = (PublicationState.Failed, failure, outside);
        targets.ForEach(s => s.ScheduledPublicationId = null);
        if (await SaveAsync(cancellationToken).ConfigureAwait(false) && targets.Count > 0)
        {
            await RecordAsync(ActivityKind.PublicationFailed, publication, targets, snapshot, cancellationToken, publication.CreatedBy).ConfigureAwait(false);
        }
    }

    /// <summary>The planned and failed publications with a screen in the person's zones, the soonest first (rules 23, 28 and 29).</summary>
    public async Task<IReadOnlyList<ScheduledPublicationView>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var publications = await db.Publications.AsNoTracking()
            .Where(p => p.State == PublicationState.Planned || p.State == PublicationState.Failed)
            .OrderBy(p => p.At).ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ViewsAsync(publications, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScheduledPublicationView?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        (await ListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(p => p.Id == id && p.State == PublicationState.Planned);

    private SchedulePlan Plan(List<Screen> screens, ScreenDirectory.Snapshot snapshot)
    {
        var held = ScreenPublishing.Held(screens);
        var waiting = screens.Where(s => s.ScheduledPublicationId is null && access.Sees(snapshot.ZoneOf(s)) && snapshot.IsPending(s)
            && !ScreenPublishing.IsHeld(s, snapshot, held)).ToList();
        var playlists = waiting.Select(s => snapshot.PlaylistOf(s.PlaylistId)).Where(p => p?.ToPublish == true).Select(p => p!.Id).ToHashSet();
        var outside = screens.FirstOrDefault(s => !access.Sees(snapshot.ZoneOf(s))
            && (playlists.Contains(s.PlaylistId ?? Guid.Empty) || playlists.Contains(s.PublishedPlaylistId ?? Guid.Empty)))?.Name;
        var planned = waiting.Select(s => PlannedScreen.Of(s, snapshot)).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return new SchedulePlan(planned, outside);
    }

    private ScreenOutcome Check(DateTimeOffset? at)
    {
        var now = clock.GetUtcNow();
        return at switch
        {
            null => ScreenOutcome.MomentMissing,
            { } moment when moment < now + ScheduledPublication.Soonest => ScreenOutcome.TooSoon,
            { } moment when moment > now + ScheduledPublication.Latest => ScreenOutcome.TooLate,
            _ => ScreenOutcome.Done,
        };
    }

    /// <summary>A planned publication the person may move, cancel or send now: theirs, or all its screens in their zones (rule 26).</summary>
    private async Task<(ScheduledPublication? Publication, List<Screen> Screens, ScreenDirectory.Snapshot Snapshot)> ManagedAsync(
        Guid id, CancellationToken cancellationToken)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var publication = await db.Publications.SingleOrDefaultAsync(p => p.Id == id && p.State == PublicationState.Planned, cancellationToken).ConfigureAwait(false);
        var targets = await db.Screens.Where(s => s.ScheduledPublicationId == id).ToListAsync(cancellationToken).ConfigureAwait(false);
        var seen = targets.All(s => access.Sees(snapshot.ZoneOf(s)));
        return publication is not null && (seen || publication.CreatedBy == access.AccountId) && targets.Any(s => access.Sees(snapshot.ZoneOf(s)))
            ? (publication, targets, snapshot) : (null, targets, snapshot);
    }

    private async Task<IReadOnlyList<ScheduledPublicationView>> ViewsAsync(List<ScheduledPublication> publications, CancellationToken cancellationToken)
    {
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var ids = publications.SelectMany(p => p.ScreenIds).ToHashSet();
        var screens = await db.Screens.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken).ConfigureAwait(false);
        var authors = await accounts.FindAsync(publications.Select(p => p.CreatedBy).Distinct(), cancellationToken).ConfigureAwait(false);
        return publications
            .Select(p => (Publication: p, Screens: p.ScreenIds.Select(screens.GetValueOrDefault).OfType<Screen>()
                .Where(s => p.State != PublicationState.Planned || s.ScheduledPublicationId == p.Id).ToList()))
            .Where(x => x.Screens.Any(s => access.Sees(snapshot.ZoneOf(s))))
            .Select(x => new ScheduledPublicationView(
                x.Publication.Id, x.Publication.At, x.Publication.State, authors.GetValueOrDefault(x.Publication.CreatedBy)?.DisplayName,
                x.Screens.Select(s => s.Name).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
                access.CanEdit && (x.Publication.CreatedBy == access.AccountId || x.Screens.All(s => access.Sees(snapshot.ZoneOf(s)))),
                x.Publication.Failure, x.Publication.Outside))
            .ToList();
    }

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

    private Task RecordAsync(
        ActivityKind kind, ScheduledPublication publication, List<Screen> targets, ScreenDirectory.Snapshot snapshot, CancellationToken cancellationToken,
        Guid? actor = null) =>
        targets.Count == 0 ? Task.CompletedTask : journal.RecordAsync(
            new Activity(kind, targets[0].Name, publication.Id, Zones: targets.Select(snapshot.ZoneOf).ToList(), Count: targets.Count, When: publication.At, Actor: actor),
            cancellationToken);
}
