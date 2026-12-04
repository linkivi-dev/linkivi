using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>Which lists use which compositions, and the lists that wait for « Publier » after a page changed (compositions.md, rule 18).</summary>
internal sealed class CompositionUses(PlaylistsDbContext db, TimeProvider clock)
{
    /// <summary>Every composition used by a list, with the lists, by name.</summary>
    public async Task<Dictionary<Guid, List<PlaylistRef>>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.Items.AsNoTracking().Where(i => i.Application == Applications.Composition)
            .Join(db.Playlists, i => i.PlaylistId, p => p.Id, (i, p) => new { i.Settings, p.Id, p.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(r => (Composition: Applications.CompositionOf(Applications.Composition, r.Settings), List: new PlaylistRef(r.Id, r.Name)))
            .Where(r => r.Composition is not null)
            .GroupBy(r => r.Composition!.Value)
            .ToDictionary(g => g.Key, g => g.Select(r => r.List).Distinct().OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    /// <summary>The lists that use these compositions wait for « Publier »; saved with the next change.</summary>
    public async Task TouchAsync(IReadOnlyCollection<Guid> compositions, CancellationToken cancellationToken)
    {
        var uses = await ListAsync(cancellationToken).ConfigureAwait(false);
        var lists = compositions.SelectMany(c => uses.GetValueOrDefault(c) ?? []).Select(l => l.Id).Distinct().ToList();
        var now = clock.GetUtcNow();
        foreach (var playlist in await db.Playlists.Where(p => lists.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            playlist.DraftRevision++;
            playlist.UpdatedAt = now;
        }
    }
}
