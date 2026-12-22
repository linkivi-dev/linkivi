using Linkivi.Google.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// « Mise à jour automatique » (applications.md, rules 124 and 129; ADR 0043): the contents whose presentation or document changed in Google since its pages were
/// taken are copied again, one copy per file, joined to them by <see cref="GoogleJoin"/> like « Mettre à jour depuis Google »; their
/// lists then wait for « Publier ». A content already updating, or whose update failed for another reason than Google not answering, is left
/// alone: its window tells why.
/// </summary>
internal sealed class GoogleFollow(PlaylistsDbContext db, IGoogleFiles files, ApplicationSettings applications, TimeProvider clock) : IGoogleFollower
{
    /// <summary>A copy that failed because Google did not answer is tried again on its own after this long, not every minute.</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(30);

    public async Task FollowAsync(CancellationToken cancellationToken = default)
    {
        var on = new List<string>();
        foreach (var application in new[] { Applications.GoogleSlides, Applications.GoogleDocs })
        {
            if (await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false))
            {
                on.Add(application);
            }
        }

        var contents = (await db.Items.AsNoTracking().Where(i => on.Contains(i.Application)).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadGooglePages(i.Application, i.Settings)!))
            .Where(x => x.Settings is { CopiedAt: not null, FileUpdatedAt: not null })
            .ToList();
        if (contents.Count == 0)
        {
            return;
        }

        var updates = await files.FindCopiesAsync(contents.Select(x => x.Settings.UpdateId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var free = contents.Where(x => x.Settings.UpdateId is not { } update || !updates.TryGetValue(update, out var copy)
            || (copy is { State: GoogleCopyState.Failed, Problem: GoogleCopyProblem.Down } && copy.RequestedAt + RetryAfter <= clock.GetUtcNow())).ToList();
        var checks = await files.CheckAsync(free.Select(x => x.Settings.FileId), cancellationToken: cancellationToken).ConfigureAwait(false);
        if (checks.Reach != GoogleReach.Ready)
        {
            return;
        }

        var changed = free.Where(x => checks.Files.TryGetValue(x.Settings.FileId, out var check)
            && check is { Gone: false, UpdatedAt: { } updated } && updated > x.Settings.FileUpdatedAt);
        foreach (var group in changed.GroupBy(x => x.Settings.FileId).ToList())
        {
            var start = await files.CopyAsync(group.Key, cancellationToken).ConfigureAwait(false);
            if (start.Reach != GoogleReach.Ready)
            {
                return;
            }

            if (start.File is null)
            {
                continue;
            }

            var waiting = await WaitAsync(group.ToDictionary(x => x.Item.Id, x => x.Settings), start.CopyId, cancellationToken).ConfigureAwait(false);
            await files.StartAsync(start.CopyId, keep: waiting, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The contents wait for the copy, read again after Google answered: a setting saved meanwhile stays, and a content whose presentation or
    /// update changed is left alone. Their list is touched too, so that a change saved at the very same moment is never written over.
    /// </summary>
    private async Task<bool> WaitAsync(Dictionary<Guid, GooglePagesSettings> read, Guid copy, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            var ids = read.Keys.ToList();
            var playlists = await db.Playlists.Where(p => db.Items.Any(i => i.PlaylistId == p.Id && ids.Contains(i.Id))).ToDictionaryAsync(p => p.Id, cancellationToken)
                .ConfigureAwait(false);
            var waiting = false;
            foreach (var item in await db.Items.Where(i => ids.Contains(i.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (Applications.ReadGooglePages(item.Application, item.Settings) is not { } now || now.FileId != read[item.Id].FileId || now.UpdateId != read[item.Id].UpdateId
                    || !playlists.TryGetValue(item.PlaylistId, out var playlist))
                {
                    continue;
                }

                item.Settings = Applications.Write(now with { UpdateId = copy, AutoCopyId = copy });
                db.Entry(playlist).Property(p => p.DraftRevision).IsModified = true;
                waiting = true;
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return waiting;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
            }
        }
    }
}
