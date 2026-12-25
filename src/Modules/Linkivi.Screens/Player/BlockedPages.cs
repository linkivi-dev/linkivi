using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Player;

/// <summary>The pages that the screens of the organization say they could not show (applications.md, rule 149).</summary>
internal sealed class BlockedPages(ScreensDbContext db, ScreenDirectory directory) : IBlockedPages
{
    public async Task<IReadOnlyList<BlockedPage>> ListAsync(CancellationToken cancellationToken = default)
    {
        var told = await db.Contacts.AsNoTracking().Where(c => c.BlockedPages != null)
            .Join(db.Screens.AsNoTracking(), c => c.ScreenId, s => s.Id, (c, s) => new { Screen = s, c.BlockedPages })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (told.Count == 0)
        {
            return [];
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        return told.SelectMany(t => t.BlockedPages!.Select(page => new BlockedPage(page, t.Screen.Name, snapshot.ZoneOf(t.Screen)))).ToList();
    }
}
