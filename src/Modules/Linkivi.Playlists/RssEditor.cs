using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The Flux RSS contents of a playlist's draft: add one, set it (applications.md, rules 47 to 54).</summary>
internal sealed class RssEditor(PlaylistsDbContext db, PlaylistChanges changes)
{
    /// <summary>A new Flux RSS content at <paramref name="position"/> (from 0), or at the end; nothing when the organization turned the application off.</summary>
    public async Task<PlaylistOutcome> AddAsync(Guid id, uint version, RssSettings settings, int? position = null, CancellationToken cancellationToken = default)
    {
        if (await db.DisabledApplications.AnyAsync(d => d.Application == Applications.Rss, cancellationToken).ConfigureAwait(false))
        {
            return PlaylistOutcome.NotFound;
        }

        return await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            var item = new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                Application = Applications.Rss,
                DurationSeconds = settings.TotalSeconds,
                Settings = Applications.Write(settings),
            };
            db.Items.Add(item);
            items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid itemId, uint version, RssSettings settings, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { Application: Applications.Rss } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            item.Settings = Applications.Write(settings);
            item.DurationSeconds = settings.TotalSeconds;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);
}
