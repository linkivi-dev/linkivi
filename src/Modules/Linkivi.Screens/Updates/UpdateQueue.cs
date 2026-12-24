using Linkivi.Screens.Player;
using Linkivi.Screens.Remote;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Updates;

/// <summary>
/// The updates of an organization go on one screen after the other (ecrans.md, rule 66; ADR 0052): the order leaves when its turn comes, since a
/// device has a minute to take it, and a failure stops those that wait. An update that waits for someone on the device leaves its place.
/// </summary>
internal sealed class UpdateQueue(ScreensDbContext db, ScreenDirectory directory, ScreenCommands commands, OfferedPlayers offered, TimeProvider clock)
{
    /// <summary>A download that no longer moves; the device saying the same again does not count.</summary>
    public static readonly TimeSpan DownloadSilence = TimeSpan.FromMinutes(5);

    /// <summary>Time to install and come back; a Raspberry Pi may first install what the new version needs.</summary>
    public static readonly TimeSpan InstallTime = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan ConfirmTime = TimeSpan.FromDays(1);

    /// <summary>What the device says of its update; false when it is over for the server.</summary>
    public async Task<bool> TellAsync(Guid screenId, Guid commandId, PlayerUpdateNews news, CancellationToken cancellationToken = default)
    {
        UpdateState? state = news.State switch
        {
            "downloading" => UpdateState.Downloading,
            "installing" => UpdateState.Installing,
            "confirm" => UpdateState.ToConfirm,
            "failed" => UpdateState.Failed,
            _ => null,
        };
        if (state is not { } next)
        {
            return true;
        }

        UpdateFailure? failure = next != UpdateState.Failed ? null : news.Reason switch
        {
            "download" => UpdateFailure.Download,
            "refused" => UpdateFailure.Refused,
            "unsupported" => UpdateFailure.Unsupported,
            _ => UpdateFailure.Install,
        };
        var (now, percent) = (clock.GetUtcNow(), Math.Clamp(news.Percent, 0, 100));
        var told = await db.Updates.Where(u => u.ScreenId == screenId && u.CommandId == commandId && PlayerUpdate.Open.Contains(u.State)).ExecuteUpdateAsync(
            set => set.SetProperty(u => u.ChangedAt, u => u.State == next && u.Percent == percent ? u.ChangedAt : now)
                .SetProperty(u => u.State, next).SetProperty(u => u.Failure, failure).SetProperty(u => u.Percent, percent),
            cancellationToken).ConfigureAwait(false) > 0;
        if (told && next is UpdateState.Failed or UpdateState.ToConfirm)
        {
            await AdvanceAsync(cancellationToken).ConfigureAwait(false);
        }

        return told;
    }

    /// <summary>Ends what is over, stops what must be, and sends the next order. Two at once: the second changes nothing, the next turn looks again.</summary>
    public async Task AdvanceAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var open = await db.Updates.Where(u => PlayerUpdate.Open.Contains(u.State)).OrderBy(u => u.AskedAt).ThenBy(u => u.Rank)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (open.Count == 0)
        {
            return;
        }

        var ids = open.Select(u => u.ScreenId).ToList();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken).ConfigureAwait(false);
        var contacts = await db.Contacts.AsNoTracking().Where(c => ids.Contains(c.ScreenId)).ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        bool Online(PlayerUpdate update) =>
            screens.TryGetValue(update.ScreenId, out var screen) && snapshot.StateOf(screen, contacts.GetValueOrDefault(screen.Id)) != ScreenState.Offline;

        foreach (var update in open)
        {
            Judge(update, contacts.GetValueOrDefault(update.ScreenId)?.PlayerVersion, Online(update), now);
        }

        await StopAfterFailureAsync(open, now, cancellationToken).ConfigureAwait(false);
        var order = open.Any(u => PlayerUpdate.OnTheirWay.Contains(u.State)) ? null : Next(open, contacts, Online, now);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return;
        }

        if (order is not null)
        {
            await commands.SendAsync(order, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The device came back in the new version, or it said nothing for too long.</summary>
    private static void Judge(PlayerUpdate update, string? version, bool online, DateTimeOffset now)
    {
        var silent = now - update.ChangedAt;
        if (version is not null && !OfferedPlayers.IsLater(update.Version, version))
        {
            (update.State, update.Percent, update.ChangedAt) = (UpdateState.Done, 100, now);
        }
        else if (update.State == UpdateState.Sent && silent >= ScreenCommand.ValidFor)
        {
            update.Fail(online ? UpdateFailure.Silent : UpdateFailure.Offline, now);
        }
        else if ((update.State == UpdateState.Downloading && silent >= DownloadSilence) || (update.State == UpdateState.Installing && silent >= InstallTime))
        {
            update.Fail(UpdateFailure.Lost, now);
        }
        else if (update.State == UpdateState.ToConfirm && silent >= ConfirmTime)
        {
            update.Fail(UpdateFailure.Unanswered, now);
        }
    }

    /// <summary>A screen that left before its turn is only passed over: nothing was tried on it. A failure stops what was asked before it, not after.</summary>
    private async Task StopAfterFailureAsync(List<PlayerUpdate> open, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var waiting = open.Where(u => u.State == UpdateState.Waiting).ToList();
        if (waiting.Count == 0)
        {
            return;
        }

        var batches = waiting.Select(u => u.BatchId).Distinct().ToList();
        var failed = await db.Updates.AsNoTracking()
            .Where(u => batches.Contains(u.BatchId) && u.State == UpdateState.Failed && u.Failure != UpdateFailure.Offline)
            .Select(u => new { u.BatchId, u.ChangedAt }).ToListAsync(cancellationToken).ConfigureAwait(false);
        failed.AddRange(open.Where(u => u.State == UpdateState.Failed && u.Failure != UpdateFailure.Offline).Select(u => new { u.BatchId, u.ChangedAt }));
        foreach (var update in waiting.Where(u => failed.Any(f => f.BatchId == u.BatchId && f.ChangedAt >= u.AskedAt)))
        {
            (update.State, update.ChangedAt) = (UpdateState.Stopped, now);
        }
    }

    private ScreenCommand? Next(List<PlayerUpdate> open, Dictionary<Guid, ScreenContact> contacts, Func<PlayerUpdate, bool> online, DateTimeOffset now)
    {
        foreach (var update in open.Where(u => u.State == UpdateState.Waiting))
        {
            if (!online(update))
            {
                update.Fail(UpdateFailure.Offline, now);
                continue;
            }

            // A later version may have been put on the server meanwhile: the device takes the one that is there.
            var order = new ScreenCommand
            {
                Id = Guid.CreateVersion7(),
                ScreenId = update.ScreenId,
                Action = RemoteAction.Update,
                Version = offered.For(contacts.GetValueOrDefault(update.ScreenId)?.PlayerType) ?? update.Version,
                AskedAt = now,
                AskedBy = update.AskedBy,
            };
            db.Commands.Add(order);
            (update.State, update.CommandId, update.Version, update.ChangedAt) = (UpdateState.Sent, order.Id, order.Version, now);
            return order;
        }

        return null;
    }
}
