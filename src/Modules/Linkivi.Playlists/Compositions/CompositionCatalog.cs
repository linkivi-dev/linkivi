using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>The library offered to the fixed parts of the scenes, and their pages as published now (without Flux RSS while it is off).</summary>
internal sealed class CompositionCatalog(PlaylistsDbContext db) : ICompositionCatalog
{
    public async Task<IReadOnlyList<CompositionSummary>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.Library.AsNoTracking().OrderByDescending(c => c.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(c => (Row: c, Doc: Applications.ReadDocument(c.Document)))
            .Select(c => new CompositionSummary(c.Row.Id, c.Row.Name, c.Doc.W, c.Doc.H))
            .ToList();

    public async Task<IReadOnlyDictionary<Guid, PublishedContent>> ContentsAsync(IEnumerable<Guid> ids, int seconds, CancellationToken cancellationToken = default)
    {
        var wanted = ids.Distinct().ToList();
        if (wanted.Count == 0)
        {
            return new Dictionary<Guid, PublishedContent>();
        }

        var rows = await db.Library.AsNoTracking().Where(c => wanted.Contains(c.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var withoutFeeds = await db.DisabledApplications.AnyAsync(d => d.Application == Applications.Rss, cancellationToken).ConfigureAwait(false);
        return rows.ToDictionary(c => c.Id, c =>
        {
            var doc = Applications.ReadDocument(c.Document);
            doc = withoutFeeds ? doc.WithoutFeeds() : doc;
            return new PublishedContent(Applications.Composition, seconds, null, ContentLook.Default) { Page = Applications.Write(doc), Media = doc.Media().ToList() };
        });
    }
}
