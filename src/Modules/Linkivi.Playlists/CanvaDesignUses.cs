using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>A list whose draft shows a Canva design, with the number of screens that show the list (medias.md, rules 18 and 19).</summary>
public sealed record CanvaDesignUser(string DesignId, Guid PlaylistId, string Name, int Screens);

/// <summary>Where the designs of the Canva account are used, for the tab « Canva » of the page Médias: one line per list and design.</summary>
internal sealed class CanvaDesignUses(PlaylistsDbContext db, IEnumerable<IPlaylistUsage> usages)
{
    public async Task<ILookup<string, CanvaDesignUser>> ReadAsync(CancellationToken cancellationToken = default)
    {
        var contents = await db.Items.AsNoTracking().Where(i => i.Application == Applications.Canva)
            .Join(db.Playlists, i => i.PlaylistId, p => p.Id, (i, p) => new { i.Application, i.Settings, p.Id, p.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (contents.Count == 0)
        {
            return Array.Empty<CanvaDesignUser>().ToLookup(u => u.DesignId);
        }

        var showings = new List<PlaylistShowing>();
        foreach (var usage in usages)
        {
            showings.AddRange(await usage.ShowingsAsync(cancellationToken).ConfigureAwait(false));
        }

        var screens = showings.GroupBy(s => s.PlaylistId).ToDictionary(g => g.Key, g => g.Select(s => s.Screen.Id).Distinct().Count());
        return contents
            .Select(c => (Design: Applications.ReadCanva(c.Application, c.Settings)?.DesignId, c.Id, c.Name))
            .Where(c => !string.IsNullOrEmpty(c.Design))
            .DistinctBy(c => (c.Design, c.Id))
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(c => new CanvaDesignUser(c.Design!, c.Id, c.Name, screens.GetValueOrDefault(c.Id)))
            .ToLookup(u => u.DesignId);
    }
}
