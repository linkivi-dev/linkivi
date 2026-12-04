using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>
/// A media on the page of a composition of the library is in use, even in no list (compositions.md, rule 26; ADR 0022,
/// amendment); a retouched image takes its place there, and the lists that use the composition wait for « Publier ».
/// </summary>
internal sealed class CompositionMediaUsage(PlaylistsDbContext db, CompositionUses uses, TimeProvider clock) : IMediaUsage
{
    public async Task<IReadOnlyList<string>> UsedByAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
        (await PagesAsync(cancellationToken).ConfigureAwait(false)).Where(p => p.Media.Contains(mediaId)).Select(p => p.Row.Name).ToList();

    public async Task<IReadOnlyList<MediaUser>> UsersAsync(CancellationToken cancellationToken = default) =>
        (await PagesAsync(cancellationToken).ConfigureAwait(false))
            .SelectMany(p => p.Media.Select(m => new MediaUser(m, p.Row.Name, $"/compositions/{p.Row.Id}", 0)))
            .ToList();

    public async Task<IReadOnlyList<Guid>> UsedAsync(CancellationToken cancellationToken = default) =>
        (await PagesAsync(cancellationToken).ConfigureAwait(false)).SelectMany(p => p.Media).Distinct().ToList();

    public async Task ReplaceAsync(Guid replaced, Guid replacement, CancellationToken cancellationToken = default)
    {
        var changed = new List<Guid>();
        foreach (var row in await db.Library.ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var doc = Applications.ReadDocument(row.Document);
            if (doc.Media().Contains(replaced))
            {
                row.Document = Applications.Write(doc.Replace(replaced, replacement));
                row.UpdatedAt = clock.GetUtcNow();
                changed.Add(row.Id);
            }
        }

        if (changed.Count > 0)
        {
            await uses.TouchAsync(changed, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<List<(SavedComposition Row, HashSet<Guid> Media)>> PagesAsync(CancellationToken cancellationToken) =>
        (await db.Library.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(r => (r, Applications.ReadDocument(r.Document).Media().ToHashSet()))
            .Where(p => p.Item2.Count > 0)
            .ToList();
}
