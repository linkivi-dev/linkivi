using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Remote;

/// <summary>
/// The life of the actions asked on the screens (ecrans.md, rule 59; ADR 0051): sent, then received by the device, or dropped after a
/// minute; a dropped sleep or wake leaves the screen as it was before.
/// </summary>
internal sealed class ScreenCommands(ScreensDbContext db, ScreenDirectory directory, ScreenSignals signals, TimeProvider clock)
{
    /// <summary>What the device reads on its stream: « restart », « refresh » (take every file again), « update » or « capture ».</summary>
    public static string OrderOf(Guid id, string action) => JsonSerializer.Serialize(new { id, action });

    public static string OrderOf(ScreenCommand command) => OrderOf(command.Id, command.Action switch
    {
        RemoteAction.Restart => "restart",
        RemoteAction.Update => "update",
        _ => "refresh",
    });

    /// <summary>The orders a device that opens its stream has not received yet, those of the last minute only.</summary>
    public async Task<IReadOnlyList<string>> WaitingAsync(Guid screenId, CancellationToken cancellationToken = default)
    {
        var since = clock.GetUtcNow() - ScreenCommand.ValidFor;
        var waiting = await db.Commands.AsNoTracking()
            .Where(c => c.ScreenId == screenId && c.State == CommandState.Sent && c.AskedAt > since && c.Action != RemoteAction.Sleep && c.Action != RemoteAction.Wake)
            .OrderBy(c => c.AskedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return waiting.Select(OrderOf).ToList();
    }

    /// <summary>The device received an order and is about to do it; false when it comes too late, or twice: it must then do nothing.</summary>
    public async Task<bool> ReceiveAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default)
    {
        var since = clock.GetUtcNow() - ScreenCommand.ValidFor;
        return await db.Commands.Where(c => c.Id == commandId && c.ScreenId == screenId && c.State == CommandState.Sent && c.AskedAt > since)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.State, CommandState.Received), cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>Whether this order is a publication asked on this screen, whose files the device takes again.</summary>
    public Task<bool> IsRefreshAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default) =>
        db.Commands.AnyAsync(c => c.Id == commandId && c.ScreenId == screenId && c.Action == RemoteAction.Publish, cancellationToken);

    /// <summary>
    /// The device reads its state: it receives the sleeps and wakes of the last minute with it, and the late ones are dropped first.
    /// True when dropping them changed the screen, to be read again.
    /// </summary>
    public async Task<bool> StateReadAsync(Guid screenId, CancellationToken cancellationToken = default)
    {
        var waiting = await db.Commands.AsNoTracking().Where(c => c.ScreenId == screenId && c.State == CommandState.Sent)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (waiting.Count == 0)
        {
            return false;
        }

        var since = clock.GetUtcNow() - ScreenCommand.ValidFor;
        var changed = waiting.Any(c => c.AskedAt <= since) && await DropLateAsync(cancellationToken).ConfigureAwait(false);
        await db.Commands
            .Where(c => c.ScreenId == screenId && c.State == CommandState.Sent && c.AskedAt > since && (c.Action == RemoteAction.Sleep || c.Action == RemoteAction.Wake))
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.State, CommandState.Received), cancellationToken).ConfigureAwait(false);
        return changed;
    }

    /// <summary>Drops the actions of the organization that no device received in a minute; true when a screen got its standby of before back.</summary>
    public async Task<bool> DropLateAsync(CancellationToken cancellationToken = default)
    {
        var since = clock.GetUtcNow() - ScreenCommand.ValidFor;
        var late = await db.Commands.Where(c => c.State == CommandState.Sent && c.AskedAt <= since).OrderByDescending(c => c.AskedAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (late.Count == 0)
        {
            return false;
        }

        var changed = new List<Screen>();
        foreach (var command in late)
        {
            command.State = CommandState.Dropped;
            if (Standby.Read(command.Undo) is not { } before)
            {
                continue;
            }

            if (await NewerAsync(command, late, cancellationToken).ConfigureAwait(false) is { } newer)
            {
                // Still on its way: if it is dropped too, the screen goes back to what it was before both.
                if (newer.State == CommandState.Sent)
                {
                    newer.Undo = command.Undo;
                }

                continue;
            }

            if (await db.Screens.SingleOrDefaultAsync(s => s.Id == command.ScreenId, cancellationToken).ConfigureAwait(false) is not { } screen)
            {
                continue;
            }

            before.GiveTo(screen);
            changed.Add(screen);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request dropped them, or someone changed the screen, at the same time: the next reading looks again.
            db.ChangeTracker.Clear();
            return false;
        }

        if (changed.Count == 0)
        {
            return false;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        changed.Distinct().ToList().ForEach(s => signals.Notify(s.Id, snapshot.RevisionOf(s)));
        return true;
    }

    /// <summary>Records an action asked on screens, saved with what it changed on them; only the last ones of each screen are kept.</summary>
    public async Task<IReadOnlyList<ScreenCommand>> AddAsync(
        IReadOnlyList<Screen> screens, RemoteAction action, Guid by, IReadOnlyDictionary<Guid, Standby>? before = null, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var commands = screens.Select(s => new ScreenCommand
        {
            Id = Guid.CreateVersion7(),
            ScreenId = s.Id,
            Action = action,
            AskedAt = now,
            AskedBy = by,
            Undo = before?[s.Id].Write(),
        }).ToList();
        db.Commands.AddRange(commands);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var command in commands)
        {
            await SendAsync(command, cancellationToken).ConfigureAwait(false);
        }

        return commands;
    }

    /// <summary>A saved action leaves for the device, unless it is in its state; only the last ones of the screen are kept.</summary>
    public async Task SendAsync(ScreenCommand command, CancellationToken cancellationToken = default)
    {
        var kept = await db.Commands.Where(c => c.ScreenId == command.ScreenId).OrderByDescending(c => c.AskedAt).Select(c => c.AskedAt)
            .Skip(ScreenCommand.Kept - 1).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        await db.Commands.Where(c => c.ScreenId == command.ScreenId && c.AskedAt < kept).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        if (command.IsOrder)
        {
            signals.Order(command.ScreenId, OrderOf(command));
        }
    }

    /// <summary>The next sleep or wake asked after a late one, unless it is dropped too: the screen already follows it.</summary>
    private Task<ScreenCommand?> NewerAsync(ScreenCommand command, List<ScreenCommand> late, CancellationToken cancellationToken)
    {
        var dropped = late.Select(c => c.Id).ToList();
        return db.Commands
            .Where(c => c.ScreenId == command.ScreenId && c.AskedAt > command.AskedAt && c.Undo != null && !dropped.Contains(c.Id) && c.State != CommandState.Dropped)
            .OrderBy(c => c.AskedAt).FirstOrDefaultAsync(cancellationToken);
    }
}
