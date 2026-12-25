using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Remote;

/// <summary>
/// Driving the screens from a distance (ecrans.md, rules 52 to 61; ADR 0051). Each action goes to the screens of the target that are online;
/// the device has a minute to receive it (<see cref="ScreenCommands"/>).
/// </summary>
internal sealed class ScreenRemote(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, ScreenPublishing publishing, ScreenCommands commands, RemoteViews views,
    ScreenSignals signals, ScreenShots shots, TimeProvider clock)
{
    /// <summary>« Jusqu'à demain 07:00 », at the company's time.</summary>
    public static readonly TimeOnly Morning = new(7, 0);

    /// <summary>The screens sleep at once, until the end asked, each at its own time (rule 53).</summary>
    public async Task<RemoteResult> SleepAsync(RemoteTarget target, SleepEnd end, CancellationToken cancellationToken = default)
    {
        if (await RefusedAsync(cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        var aimed = await AimAsync(target, cancellationToken).ConfigureAwait(false);
        var snapshot = aimed.Snapshot;
        Standby SleepOf(Screen screen)
        {
            DateTime? until = end switch
            {
                SleepEnd.Morning => snapshot.Today.AddDays(1).ToDateTime(Morning),
                SleepEnd.Schedule => snapshot.NextWakeOf(screen),
                _ => null,
            };
            return new(snapshot.Now, until is { } local ? snapshot.MomentOf(local) : null, access.AccountId, null);
        }

        return await ChangeAsync(aimed, aimed.Online, RemoteAction.Sleep, SleepOf, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>For each screen of the target the person sees, when its schedules next bring it back from a standby, in the company's time.</summary>
    public async Task<IReadOnlyList<DateTime?>> NextWakesAsync(RemoteTarget target, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var aimed = await AimAsync(target, cancellationToken).ConfigureAwait(false);
        return aimed.All.Select(aimed.Snapshot.NextWakeOf).ToList();
    }

    /// <summary>
    /// The end of a standby asked by hand; during a programmed one, two hours awake (« Rallumer », rules 46 and 54). In every offer: a screen
    /// must never stay asleep for a change of offer (rule 61).
    /// </summary>
    public async Task<RemoteResult> WakeAsync(RemoteTarget target, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var aimed = await AimAsync(target, cancellationToken).ConfigureAwait(false);
        var asleep = aimed.Online.Where(aimed.Snapshot.IsAsleep).ToList();
        return aimed.Online.Count > 0 && asleep.Count == 0
            ? new(ScreenOutcome.NotAsleep)
            : await ChangeAsync(aimed, asleep, RemoteAction.Wake, null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The players start again, without erasing anything (rule 56).</summary>
    public async Task<RemoteResult> RestartAsync(RemoteTarget target, CancellationToken cancellationToken = default)
    {
        if (await RefusedAsync(cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        var aimed = await AimAsync(target, cancellationToken).ConfigureAwait(false);
        if (aimed.Online.Count == 0)
        {
            return aimed.Nothing;
        }

        await commands.AddAsync(aimed.Online, RemoteAction.Restart, access.AccountId, cancellationToken: cancellationToken).ConfigureAwait(false);
        return new(ScreenOutcome.Done, aimed.Online.Count, aimed.Offline);
    }

    /// <summary>
    /// « Forcer publier » (rule 57): the screens are published now, up to date or not, and take all their files again. What waits is told first,
    /// unless <paramref name="confirmed"/>.
    /// </summary>
    public async Task<RemoteResult> PublishAsync(RemoteTarget target, bool confirmed, CancellationToken cancellationToken = default)
    {
        if (await RefusedAsync(cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        var aimed = await AimAsync(target, cancellationToken).ConfigureAwait(false);
        if (aimed.Online.Count == 0)
        {
            return aimed.Nothing;
        }

        if (!confirmed && aimed.Online.Any(aimed.Snapshot.IsPending))
        {
            return new(ScreenOutcome.ToConfirm, aimed.Online.Count, aimed.Offline)
            {
                Pending = await publishing.PendingAsync(aimed.Online, cancellationToken).ConfigureAwait(false),
            };
        }

        var published = await publishing.ForceAsync(aimed.Online.Select(s => s.Id).ToHashSet(), cancellationToken).ConfigureAwait(false);
        if (published.Outcome != ScreenOutcome.Done)
        {
            return new(published.Outcome, Outside: published.Outside);
        }

        await commands.AddAsync(aimed.Online, RemoteAction.Publish, access.AccountId, cancellationToken: cancellationToken).ConfigureAwait(false);
        return new(ScreenOutcome.Done, aimed.Online.Count, aimed.Offline);
    }

    /// <summary>One image of what the screen shows now (rule 58), for whoever sees the screen; null when it cannot be asked.</summary>
    public async Task<Shot?> ShotAsync(Guid screenId, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        if (!await views.OfferedAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var contact = await db.Contacts.AsNoTracking().SingleOrDefaultAsync(c => c.ScreenId == screenId, cancellationToken).ConfigureAwait(false);
        if (await db.Screens.AsNoTracking().SingleOrDefaultAsync(s => s.Id == screenId, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen))
            || snapshot.StateOf(screen, contact) is ScreenState.Offline or ScreenState.Asleep || !GivesImages(contact?.PlayerType))
        {
            return null;
        }

        return await shots.AskAsync(screenId, id => signals.Order(screenId, ScreenCommands.OrderOf(id, "capture")), clock, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A page in a browser cannot see its own picture (rule 58).</summary>
    public static bool GivesImages(string? playerType) => playerType is not (null or "web");

    private async Task<RemoteResult?> RefusedAsync(CancellationToken cancellationToken)
    {
        access.DemandEdit();
        return await views.OfferedAsync(cancellationToken).ConfigureAwait(false) ? null : new(ScreenOutcome.NotOffered);
    }

    /// <summary>Changes the standby of the screens, tells them at once, and keeps the one before in case they do not receive it (rule 59).</summary>
    private async Task<RemoteResult> ChangeAsync(
        Aimed aimed, IReadOnlyList<Screen> screens, RemoteAction action, Func<Screen, Standby>? sleep, CancellationToken cancellationToken)
    {
        if (screens.Count == 0)
        {
            return aimed.Nothing;
        }

        var before = screens.ToDictionary(s => s.Id, Standby.Of);
        foreach (var screen in screens)
        {
            var awake = aimed.Snapshot.IsProgrammedAsleep(screen) ? aimed.Snapshot.Now.Add(ScreenService.AwakeFor) : screen.AwakeUntil;
            (sleep?.Invoke(screen) ?? new Standby(null, null, null, awake)).GiveTo(screen);
        }

        try
        {
            await commands.AddAsync(screens, action, access.AccountId, before, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new(ScreenOutcome.Changed);
        }

        foreach (var screen in screens)
        {
            signals.Notify(screen.Id, aimed.Snapshot.RevisionOf(screen));
        }

        return new(ScreenOutcome.Done, screens.Count, aimed.Offline);
    }

    private async Task<Aimed> AimAsync(RemoteTarget target, CancellationToken cancellationToken)
    {
        await commands.DropLateAsync(cancellationToken).ConfigureAwait(false);
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = (await db.Screens.ToListAsync(cancellationToken).ConfigureAwait(false))
            .Where(s => (target.IsZone ? snapshot.ZoneOf(s) : s.Id) == target.Id && access.Sees(snapshot.ZoneOf(s))).ToList();
        var ids = screens.Select(s => s.Id).ToList();
        var contacts = await db.Contacts.AsNoTracking().Where(c => ids.Contains(c.ScreenId)).ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        return new(snapshot, screens, screens.Where(s => snapshot.StateOf(s, contacts.GetValueOrDefault(s.Id)) != ScreenState.Offline).ToList());
    }

    /// <summary>The screens of a target the person sees, and those of them that can receive something now.</summary>
    private sealed record Aimed(ScreenDirectory.Snapshot Snapshot, IReadOnlyList<Screen> All, IReadOnlyList<Screen> Online)
    {
        public int Offline => All.Count - Online.Count;

        public RemoteResult Nothing => new(All.Count == 0 ? ScreenOutcome.NotFound : ScreenOutcome.Offline);
    }
}
