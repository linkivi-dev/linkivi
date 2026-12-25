using Linkivi.Playlists.Compositions;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>Which lists use which pages, and the package of each page as it is now.</summary>
internal static class HtmlPageUses
{
    /// <summary>Every page used by a list, with the lists, by name.</summary>
    public static async Task<Dictionary<Guid, List<PlaylistRef>>> ListAsync(PlaylistsDbContext db, CancellationToken cancellationToken)
    {
        var rows = await db.Items.AsNoTracking().Where(i => i.Application == Applications.HtmlPage)
            .Join(db.Playlists, i => i.PlaylistId, p => p.Id, (i, p) => new { i.Settings, p.Id, p.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(r => (Page: Applications.ReadHtmlPage(Applications.HtmlPage, r.Settings)!.PageId, List: new PlaylistRef(r.Id, r.Name)))
            .GroupBy(r => r.Page)
            .ToDictionary(g => g.Key, g => g.Select(r => r.List).Distinct().OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    /// <summary>The package of each page as last saved: what a publication sends to the screens.</summary>
    public static async Task<IReadOnlyDictionary<Guid, Guid>> DocumentsAsync(PlaylistsDbContext db, CancellationToken cancellationToken) =>
        await db.HtmlPages.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.DocumentId, cancellationToken).ConfigureAwait(false);
}
