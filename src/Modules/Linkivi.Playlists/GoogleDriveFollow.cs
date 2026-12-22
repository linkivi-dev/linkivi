using Linkivi.Google.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// « Mise à jour automatique » of the Google Drive contents (applications.md, rule 130 bis), as <see cref="GoogleFollow"/> for the presentations and
/// the documents: the files changed in Google are copied again, one copy per file, and join their contents through <see cref="GoogleDriveJoin"/>;
/// the lists then wait for « Publier ».
/// </summary>
internal sealed class GoogleDriveFollow(PlaylistsDbContext db, IGoogleFiles files, ApplicationSettings applications, TimeProvider clock) : IGoogleFollower
{
    public async Task FollowAsync(CancellationToken cancellationToken = default)
    {
        if (!await applications.IsOnAsync(Applications.GoogleDrive, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var shown = (await db.Items.AsNoTracking().Where(i => i.Application == Applications.GoogleDrive).ToListAsync(cancellationToken).ConfigureAwait(false))
            .SelectMany(i => Applications.ReadGoogleDrive(i.Application, i.Settings)!.Files.Select(f => (i.Id, File: f)))
            .Where(x => x.File is { CopiedAt: not null, FileUpdatedAt: not null }).ToList();
        if (shown.Count == 0)
        {
            return;
        }

        var updates = await files.FindCopiesAsync(shown.Select(x => x.File.UpdateId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var free = shown.Where(x => Update(x.File) is not { State: GoogleCopyState.Waiting or GoogleCopyState.Running }).ToList();
        var checks = await files.CheckAsync(free.Select(x => x.File.FileId), cancellationToken: cancellationToken).ConfigureAwait(false);
        if (checks.Reach != GoogleReach.Ready)
        {
            return;
        }

        var changed = free.Where(x => checks.Files.TryGetValue(x.File.FileId, out var check)
            && check is { Gone: false, UpdatedAt: { } updated } && updated > x.File.FileUpdatedAt && Again(Update(x.File), updated)).ToLookup(x => x.Id, x => x.File);
        GoogleCopyView? Update(GoogleDriveFile file) => file.UpdateId is { } update ? updates.GetValueOrDefault(update) : null;
        if (changed.Count == 0)
        {
            return;
        }

        var starts = await files.CopyManyAsync(changed.SelectMany(g => g).Select(f => f.FileId).Distinct().ToList(), cancellationToken).ConfigureAwait(false);
        var waited = await WaitAsync(changed, starts.ToDictionary(s => s.File!.Id), cancellationToken).ConfigureAwait(false);
        foreach (var kept in starts.GroupBy(s => waited.Contains(s.CopyId)))
        {
            await files.StartAsync(kept.Select(s => s.CopyId).ToList(), keep: kept.Key, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Whether a file changed is copied once more after an update that did not join its content: Google was down a while ago, or the file changed
    /// again since that update.
    /// </summary>
    private bool Again(GoogleCopyView? last, DateTimeOffset updated) => last switch
    {
        null => true,
        { State: GoogleCopyState.Failed, Problem: GoogleCopyProblem.Down } => last.RequestedAt + GoogleFollow.RetryAfter <= clock.GetUtcNow(),
        _ => updated > (last.FileUpdatedAt ?? last.RequestedAt),
    };

    /// <summary>
    /// The contents wait for the copies, read again after Google answered: a setting saved meanwhile stays, a file removed or already updating is
    /// left alone, and a change saved at the very same moment is never written over. Gives the copies a content waits for.
    /// </summary>
    private async Task<HashSet<Guid>> WaitAsync(ILookup<Guid, GoogleDriveFile> read, Dictionary<string, GoogleCopyStart> starts, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            var waited = new HashSet<Guid>();
            var ids = read.Select(g => g.Key).ToList();
            var playlists = await db.Playlists.Where(p => db.Items.Any(i => i.PlaylistId == p.Id && ids.Contains(i.Id))).ToDictionaryAsync(p => p.Id, cancellationToken)
                .ConfigureAwait(false);
            foreach (var item in await db.Items.Where(i => ids.Contains(i.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (Applications.ReadGoogleDrive(item.Application, item.Settings) is not { } now || !playlists.TryGetValue(item.PlaylistId, out var playlist))
                {
                    continue;
                }

                var asked = now.Files.Where(f => starts.ContainsKey(f.FileId) && read[item.Id].Any(r => r.FileId == f.FileId && r.UpdateId == f.UpdateId))
                    .ToDictionary(f => f.FileId, f => starts[f.FileId]);
                if (asked.Count == 0)
                {
                    continue;
                }

                item.Settings = Applications.Write(now with { Files = GoogleDriveEditor.Asked(now.Files, asked, auto: true) });
                db.Entry(playlist).Property(p => p.DraftRevision).IsModified = true;
                waited.UnionWith(asked.Values.Select(s => s.CopyId));
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return waited;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
            }
        }
    }
}
