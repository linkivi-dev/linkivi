using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>The Page HTML contents of a playlist's draft: add some, set one (applications.md, rules 145 and 146).</summary>
internal sealed class HtmlPageContents(ApplicationSettings applications, PlaylistChanges changes, PlaylistsDbContext db)
{
    /// <summary>One content per page, in the order chosen, at <paramref name="position"/> (from 0) or at the end.</summary>
    public async Task<PlaylistOutcome> AddAsync(Guid id, uint version, IReadOnlyList<Guid> pages, int? position = null, CancellationToken cancellationToken = default)
    {
        if (pages.Count == 0)
        {
            return PlaylistOutcome.NothingChosen;
        }

        if (!await applications.IsOnAsync(Applications.HtmlPage, cancellationToken).ConfigureAwait(false)
            || await db.HtmlPages.CountAsync(p => pages.Contains(p.Id), cancellationToken).ConfigureAwait(false) != pages.Distinct().Count())
        {
            return PlaylistOutcome.NotFound;
        }

        return await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            var added = pages.Select(page => new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                Application = Applications.HtmlPage,
                DurationSeconds = HtmlPageSettings.DefaultSeconds,
                Settings = Applications.Write(new HtmlPageSettings { PageId = page }),
            }).ToList();
            db.Items.AddRange(added);
            items.InsertRange(Math.Clamp(position ?? items.Count, 0, items.Count), added);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A new page made from a list joins it at the end, or at <paramref name="position"/> (from 0).</summary>
    public async Task JoinAsync(Guid playlistId, Guid page, int? position, CancellationToken cancellationToken)
    {
        if (await db.Playlists.AsNoTracking().Where(p => p.Id == playlistId).Select(p => (uint?)p.Version).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } version)
        {
            await AddAsync(playlistId, version, [page], position, cancellationToken).ConfigureAwait(false);
        }
    }

    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid itemId, uint version, HtmlPageSettings settings, int seconds, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { Application: Applications.HtmlPage } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            item.Settings = Applications.Write(settings);
            item.DurationSeconds = seconds;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);
}
