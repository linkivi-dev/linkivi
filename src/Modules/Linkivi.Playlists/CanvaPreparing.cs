using Linkivi.Canva.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// The Canva contents not on the screens yet (applications.md, rule 102): their first export waits or runs. An update keeps the pages shown,
/// and a failed export is told in the list, so neither counts.
/// </summary>
internal sealed class CanvaPreparing(PlaylistsDbContext db, ICanvaDesigns designs) : IPreparingContents
{
    public async Task<IReadOnlyList<PreparingContent>> FindAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlistIds);
        if (playlistIds.Count == 0)
        {
            return [];
        }

        var items = await db.Items.AsNoTracking().Where(i => playlistIds.Contains(i.PlaylistId) && i.Application == Applications.Canva)
            .Select(i => new { i.PlaylistId, i.Application, i.Settings }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var first = items.Select(i => (i.PlaylistId, Canva: Applications.ReadCanva(i.Application, i.Settings)))
            .Where(x => x.Canva is { ExportedAt: null })
            .Select(x => (x.PlaylistId, Canva: x.Canva!))
            .ToList();
        if (first.Count == 0)
        {
            return [];
        }

        var exports = await designs.FindExportsAsync(first.Select(x => x.Canva.ExportId), cancellationToken).ConfigureAwait(false);
        var running = first.Where(x => exports.GetValueOrDefault(x.Canva.ExportId) is { State: CanvaExportState.Waiting or CanvaExportState.Running }).ToList();
        if (running.Count == 0)
        {
            return [];
        }

        var ids = running.Select(x => x.PlaylistId).Distinct().ToList();
        var names = await db.Playlists.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken).ConfigureAwait(false);
        return running.Select(x => new PreparingContent(x.PlaylistId, names.GetValueOrDefault(x.PlaylistId, ""), x.Canva.NameShown)).ToList();
    }
}
