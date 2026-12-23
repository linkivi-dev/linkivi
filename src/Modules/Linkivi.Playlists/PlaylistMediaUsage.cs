using Linkivi.Media.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>A media used by a playlist, in its draft or its published version, cannot be deleted (spec medias.md, rule 9).</summary>
internal sealed class PlaylistMediaUsage(PlaylistsDbContext db, PlaylistChanges changes, IEnumerable<IPlaylistUsage> usages, TimeProvider clock)
    : IMediaUsage
{
    public async Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default)
    {
        var links = await db.MediaLinks.Join(db.Playlists, l => l.PlaylistId, p => p.Id, (l, p) => new { l.MediaId, p.Id, p.Name })
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        if (links.Count == 0)
        {
            return [];
        }

        var screens = new List<PlaylistShowing>();
        foreach (var usage in usages)
        {
            screens.AddRange(await usage.ShowingsAsync(cancellationToken).ConfigureAwait(false));
        }

        var counts = screens.GroupBy(s => s.PlaylistId).ToDictionary(g => g.Key, g => g.Select(s => s.Screen.Id).Distinct().Count());
        return links.Select(l => new MediaUser(l.MediaId, l.Name, $"/playlists/{l.Id}", counts.GetValueOrDefault(l.Id))).ToList();
    }

    public async Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        await db.MediaLinks.Where(l => l.MediaId == mediaId)
            .Join(db.Playlists, l => l.PlaylistId, p => p.Id, (_, p) => p.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) =>
        // A copy being converted for the contents that wait for it is in use too (applications.md, rule 135).
        await db.MediaLinks.Select(l => l.MediaId).Union(db.PickedFiles.Where(f => f.NextMediaId != null).Select(f => f.NextMediaId!.Value))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>The contents keep their settings; each playlist changed waits for « Publier » like any other change.</summary>
    public async Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default)
    {
        var ids = await db.MediaLinks.Where(l => l.MediaId == replaced).Select(l => l.PlaylistId).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var playlist in await db.Playlists.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var items = await db.Items.Where(i => i.PlaylistId == playlist.Id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
            var changed = false;
            foreach (var item in items)
            {
                if (Applications.Read(item.Application, item.Settings) is { } settings && settings.MediaId == replaced)
                {
                    item.Settings = Applications.Write(settings with { MediaId = replacement });
                    changed = true;
                }
                else if (Applications.ReadSlideshow(item.Application, item.Settings) is { } slides && slides.Media.Any(m => m.MediaId == replaced))
                {
                    item.Settings = Applications.Write(slides with { Media = slides.Media.Select(m => m.MediaId == replaced ? m with { MediaId = replacement } : m).ToList() });
                    changed = true;
                }
            }

            if (changed)
            {
                playlist.DraftRevision++;
                playlist.UpdatedAt = clock.GetUtcNow();
            }

            await changes.KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
