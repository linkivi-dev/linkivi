using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Screens.Updates;

/// <summary>What asking for updates did.</summary>
public enum AskOutcome
{
    Started,

    /// <summary>Android 9 to 11: the person must know that someone must be there (rule 67).</summary>
    ToConfirm,
    Offline,

    /// <summary>Already up to date, on its way, or not updatable from here.</summary>
    Nothing,
}

internal sealed record AskResult(AskOutcome Outcome, int Count = 0, PlayerStatus? Player = null);

/// <summary>The players of the person's zones and their updates (ecrans.md, rules 62 to 68), in every offer.</summary>
internal sealed class PlayerUpdates(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, OfferedPlayers offered, UpdateQueue queue, TimeProvider clock) : IPlayerUpdates
{
    public async Task<IReadOnlyList<PlayerStatus>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var contacts = await db.Contacts.AsNoTracking().ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        var updates = await db.Updates.AsNoTracking().ToDictionaryAsync(u => u.ScreenId, cancellationToken).ConfigureAwait(false);
        return screens.Select(s => (Screen: s, Zone: snapshot.Zones.FirstOrDefault(z => z.Id == snapshot.ZoneOf(s))))
            .Where(s => s.Zone is not null && access.Sees(s.Zone.Id))
            .Select(s => PlayerStatus.Of(
                s.Screen, s.Zone!, contacts.GetValueOrDefault(s.Screen.Id), updates.GetValueOrDefault(s.Screen.Id), offered,
                snapshot.StateOf(s.Screen, contacts.GetValueOrDefault(s.Screen.Id)) != ScreenState.Offline, snapshot.Now))
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        if (!access.CanEdit)
        {
            return 0;
        }

        var (android, raspberry) = (offered.For(OfferedPlayers.Android), offered.For(OfferedPlayers.RaspberryPi));
        if (android is null && raspberry is null)
        {
            return 0;
        }

        // Most pages stop here: every player is up to date.
        var late = (await db.Contacts.AsNoTracking()
                .Where(c => (c.PlayerType == OfferedPlayers.Android && c.PlayerVersion != android && c.UpdateMode != UpdateMode.Store)
                    || (c.PlayerType == OfferedPlayers.RaspberryPi && c.PlayerVersion != raspberry))
                .Select(c => new { c.ScreenId, c.PlayerType, c.PlayerVersion }).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Where(c => OfferedPlayers.IsLater(offered.For(c.PlayerType), c.PlayerVersion)).Select(c => c.ScreenId).ToList();
        if (late.Count == 0)
        {
            return 0;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().Where(s => late.Contains(s.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return screens.Count(s => access.Sees(snapshot.ZoneOf(s)));
    }

    public async Task<IReadOnlyList<FollowedUpdate>> FollowedAsync(CancellationToken cancellationToken = default)
    {
        var me = access.AccountId;
        var followed = await db.Updates.AsNoTracking().Where(u => u.Followed && u.AskedBy == me).OrderBy(u => u.AskedAt).ThenBy(u => u.Rank)
            .Join(db.Screens, u => u.ScreenId, s => s.Id, (u, s) => new { s.Name, Update = u }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return followed.Count < 2 ? []
            : followed.Select(f => new FollowedUpdate(f.Update.ScreenId, f.Name, f.Update.State, f.Update.Percent, f.Update.Failure, f.Update.Version)).ToList();
    }

    /// <summary>Closes the panel; what is still on its way goes on, and shows in the tab.</summary>
    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        var me = access.AccountId;
        await db.Updates.Where(u => u.AskedBy == me && u.Followed).ExecuteUpdateAsync(set => set.SetProperty(u => u.Followed, false), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>« Mettre à jour » of a line; <paramref name="confirmed"/> once the person read that someone must be at the device.</summary>
    public async Task<AskResult> StartAsync(Guid screenId, bool confirmed, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var player = (await ListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(p => p.ScreenId == screenId);
        if (player is not { Ready: true })
        {
            return new(player is { Online: false, IsLate: true } ? AskOutcome.Offline : AskOutcome.Nothing, Player: player);
        }

        if (player.OnDevice && !confirmed)
        {
            return new(AskOutcome.ToConfirm, Player: player);
        }

        var added = await AskAsync([player], cancellationToken).ConfigureAwait(false);
        return new(added > 0 ? AskOutcome.Started : AskOutcome.Nothing, added, player);
    }

    /// <summary>« Tout mettre à jour »: every player that needs nobody, and those the person ticked among the others (rule 67).</summary>
    public async Task<AskResult> StartAllAsync(IReadOnlySet<Guid> ticked, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var ready = (await ListAsync(cancellationToken).ConfigureAwait(false)).Where(p => p.Ready && (!p.OnDevice || ticked.Contains(p.ScreenId)))
            .OrderBy(p => p.OnDevice).ToList();
        if (ready.Count == 0)
        {
            return new(AskOutcome.Nothing);
        }

        var added = await AskAsync(ready, cancellationToken).ConfigureAwait(false);
        return new(added > 0 ? AskOutcome.Started : AskOutcome.Nothing, added, ready[0]);
    }

    /// <summary>Puts them in the queue and tells how many: someone else may ask for some of them at the same time, theirs go on and the others are asked again.</summary>
    private async Task<int> AskAsync(List<PlayerStatus> players, CancellationToken cancellationToken)
    {
        for (var tries = 0; players.Count > 0 && tries < 3; tries++)
        {
            if (await AddAsync(players, cancellationToken).ConfigureAwait(false))
            {
                await queue.AdvanceAsync(cancellationToken).ConfigureAwait(false);
                return players.Count;
            }

            var ids = players.Select(p => p.ScreenId).ToHashSet();
            players = (await ListAsync(cancellationToken).ConfigureAwait(false)).Where(p => p.Ready && ids.Contains(p.ScreenId)).OrderBy(p => p.OnDevice).ToList();
        }

        return 0;
    }

    /// <summary>False when one of them was changed meanwhile: nothing was added.</summary>
    private async Task<bool> AddAsync(List<PlayerStatus> players, CancellationToken cancellationToken)
    {
        var (now, me) = (clock.GetUtcNow(), access.AccountId);
        var ids = players.Select(p => p.ScreenId).ToList();
        var going = await db.Updates.AsNoTracking().Where(u => PlayerUpdate.Open.Contains(u.State) && u.State != UpdateState.ToConfirm)
            .Select(u => (Guid?)u.BatchId).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (going is null)
        {
            await CloseAsync(cancellationToken).ConfigureAwait(false);
        }

        var batch = going ?? Guid.CreateVersion7();
        var known = await db.Updates.Where(u => ids.Contains(u.ScreenId)).ToDictionaryAsync(u => u.ScreenId, cancellationToken).ConfigureAwait(false);
        foreach (var (player, rank) in players.Select((p, i) => (p, i)))
        {
            if (!known.TryGetValue(player.ScreenId, out var update))
            {
                update = new PlayerUpdate { ScreenId = player.ScreenId, Version = player.Offered! };
                db.Updates.Add(update);
            }

            (update.BatchId, update.Rank, update.Version, update.AskedAt, update.AskedBy) = (batch, rank, player.Offered!, now, me);
            (update.State, update.Failure, update.Percent, update.CommandId, update.ChangedAt, update.Followed) = (UpdateState.Waiting, null, 0, null, now, true);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException error) when (error is DbUpdateConcurrencyException
            || error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
