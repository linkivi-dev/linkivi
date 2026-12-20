using Linkivi.Immich.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// « Mise à jour automatique » (applications.md, rule 117; ADR 0039): the contents whose album changed in Immich since their copy are copied
/// again, the items already copied kept, and joined to them by <see cref="ImmichJoin"/> like « Mettre à jour depuis Immich »; their lists then
/// wait for « Publier ». An album gone says « Album introuvable dans Immich ». A content already updating is left alone.
/// </summary>
internal sealed class ImmichFollow(PlaylistsDbContext db, IImmichCopies copies) : IImmichFollower
{
    public async Task FollowAsync(CancellationToken cancellationToken = default)
    {
        var contents = (await db.Items.Where(i => i.Application == Applications.Immich).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadImmich(i.Application, i.Settings)!))
            .Where(x => x.Settings is { CopiedAt: not null, AlbumChangedAt: not null } && x.Settings.AlbumId.Length > 0)
            .ToList();
        var running = await copies.FindAsync(contents.Select(x => x.Settings.UpdateId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var free = contents.Where(x => x.Settings.UpdateId is not { } update || !running.TryGetValue(update, out var copy)
            || copy.State is ImmichCopyState.Failed).ToList();
        foreach (var album in free.GroupBy(x => x.Settings.AlbumId).ToList())
        {
            if (await copies.CheckAsync(album.Key, cancellationToken).ConfigureAwait(false) is not { } check)
            {
                continue;
            }

            foreach (var (item, settings) in album)
            {
                if (check.Album is not { } found)
                {
                    item.Settings = Applications.Write(settings with { AlbumGone = true });
                    continue;
                }

                if (found.ChangedAt <= settings.AlbumChangedAt && !settings.AlbumGone)
                {
                    continue;
                }

                var start = await copies.StartAsync(album.Key, settings.Asked, ImmichEditor.Kept(settings), cancellationToken).ConfigureAwait(false);
                if (start.Id is { } id)
                {
                    item.Settings = Applications.Write(settings with { UpdateId = id, AutoCopyId = id });
                }
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
