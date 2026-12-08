using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>The compositions of a playlist that do not have the shape of the part they play in (compositions.md, rule 2 quater).</summary>
internal sealed class CompositionShapes(PlaylistsDbContext db) : ICompositionShapes
{
    public async Task<IReadOnlyList<CompositionShape>> OddAsync(Guid playlistId, int w, int h, CancellationToken cancellationToken = default)
    {
        var items = await db.Items.AsNoTracking()
            .Where(i => i.PlaylistId == playlistId && i.Application == Applications.Composition)
            .OrderBy(i => i.Position)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var ids = items.Select(i => Applications.CompositionOf(i.Application, i.Settings)).OfType<Guid>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var pages = await db.Library.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken).ConfigureAwait(false);
        return ids.Where(pages.ContainsKey)
            .Select(id => (Row: pages[id], Doc: Applications.ReadDocument(pages[id].Document)))
            .Where(c => !SceneParts.SameShape(c.Doc.W, c.Doc.H, w, h))
            .Select(c => new CompositionShape(c.Row.Id, c.Row.Name, c.Doc.W, c.Doc.H))
            .ToList();
    }
}
