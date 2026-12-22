using Linkivi.Google.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// « Mise à jour automatique » (applications.md, rule 124; ADR 0043): the contents whose presentation changed in Google since their slides were
/// taken are copied again, one copy per presentation, joined to them by <see cref="GoogleJoin"/> like « Mettre à jour depuis Google »; their
/// lists then wait for « Publier ». A content already updating, or whose update failed for another reason than Google not answering, is left
/// alone: its window tells why.
/// </summary>
internal sealed class GoogleFollow(PlaylistsDbContext db, IGoogleFiles files) : IGoogleFollower
{
    public async Task FollowAsync(CancellationToken cancellationToken = default)
    {
        var contents = (await db.Items.Where(i => i.Application == Applications.GoogleSlides).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadGoogleSlides(i.Application, i.Settings)!))
            .Where(x => x.Settings is { CopiedAt: not null, FileUpdatedAt: not null })
            .ToList();
        if (contents.Count == 0)
        {
            return;
        }

        var updates = await files.FindCopiesAsync(contents.Select(x => x.Settings.UpdateId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var free = contents.Where(x => x.Settings.UpdateId is not { } update || !updates.TryGetValue(update, out var copy)
            || copy is { State: GoogleCopyState.Failed, Problem: GoogleCopyProblem.Down }).ToList();
        var checks = await files.CheckAsync(free.Select(x => x.Settings.FileId), cancellationToken).ConfigureAwait(false);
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

            foreach (var (item, settings) in group)
            {
                item.Settings = Applications.Write(settings with { UpdateId = start.CopyId, AutoCopyId = start.CopyId });
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await files.StartAsync(start.CopyId, keep: true, cancellationToken).ConfigureAwait(false);
        }
    }
}
