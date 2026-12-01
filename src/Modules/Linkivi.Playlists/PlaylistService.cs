using Linkivi.Media.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The playlists of the current organization: list, create, rename, publish, delete (spec listes.md).</summary>
internal sealed class PlaylistService(
    PlaylistsDbContext db, PlaylistAccess access, PlaylistChanges changes, IMediaLibrary library, IEnumerable<IPlaylistUsage> usages,
    IEnumerable<IPlaylistPublication> publications, TimeProvider clock)
{
    /// <summary>All the playlists, by name (rule 5).</summary>
    public async Task<IReadOnlyList<PlaylistCard>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var playlists = await db.Playlists.OrderBy(p => p.Name).ThenBy(p => p.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        var items = (await db.Items.OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false)).ToLookup(i => i.PlaylistId);
        var cards = new List<PlaylistCard>();
        foreach (var playlist in playlists)
        {
            var contents = items[playlist.Id].ToList();
            var mosaic = contents.Select(i => Applications.MediaOf(i.Application, i.Settings)).OfType<Guid>().Take(4).ToList();
            var screens = await ScreensAsync(playlist.Id, cancellationToken).ConfigureAwait(false);
            cards.Add(new PlaylistCard(playlist.Id, playlist.Name, contents.Count, contents.Sum(i => i.DurationSeconds), screens.Count, StateOf(playlist), mosaic));
        }

        return cards;
    }

    public async Task<PlaylistView?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        if (await db.Playlists.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return null;
        }

        var items = await db.Items.AsNoTracking().Where(i => i.PlaylistId == id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
        var mediaIds = items.Select(i => Applications.MediaOf(i.Application, i.Settings)).OfType<Guid>();
        var media = await library.FindAsync(mediaIds, cancellationToken).ConfigureAwait(false);
        var contents = new List<ContentView>();
        var startsAt = 0;
        foreach (var item in items)
        {
            var mediaId = Applications.MediaOf(item.Application, item.Settings);
            var image = mediaId is { } known && media.TryGetValue(known, out var found) ? found : null;
            contents.Add(new ContentView(item.Id, item.Application, item.DurationSeconds, startsAt, mediaId, image?.Name ?? "", image?.Width ?? 0, image?.Height ?? 0, image?.Duration));
            startsAt += item.DurationSeconds;
        }

        var screens = await ScreensAsync(id, cancellationToken).ConfigureAwait(false);
        return new PlaylistView(playlist.Id, playlist.Name, playlist.Version, StateOf(playlist), playlist.PublishedAt, contents, screens);
    }

    public async Task<(PlaylistOutcome Outcome, Guid Id)> CreateAsync(string? name, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (Check(name, out var trimmed) is { } refused)
        {
            return (refused, Guid.Empty);
        }

        var playlist = new Playlist { Id = Guid.CreateVersion7(), Name = trimmed, CreatedAt = clock.GetUtcNow(), CreatedBy = access.AccountId };
        db.Playlists.Add(playlist);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (PlaylistOutcome.Done, playlist.Id);
    }

    public Task<PlaylistOutcome> RenameAsync(Guid id, string? name, uint version, CancellationToken cancellationToken = default)
    {
        if (Check(name, out var trimmed) is { } refused)
        {
            return Task.FromResult(refused);
        }

        return changes.ApplyAsync(id, version, (playlist, _) =>
        {
            playlist.Name = trimmed;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);
    }

    /// <summary>Freezes the draft for every screen of the playlist (rules 7 to 9 and 12).</summary>
    public async Task<PlaylistOutcome> PublishAsync(Guid id, uint version, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var screens = await ScreensAsync(id, cancellationToken).ConfigureAwait(false);
        if (access.OutOfScope(screens) is not null)
        {
            return PlaylistOutcome.OutOfScope;
        }

        var outcome = await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            if (items.Count == 0)
            {
                return Task.FromResult(PlaylistOutcome.Empty);
            }

            if (playlist.PublishedRevision == playlist.DraftRevision)
            {
                return Task.FromResult(PlaylistOutcome.NothingToPublish);
            }

            playlist.PublishedContent = Applications.Serialize(items.Select(i => new PublishedItem(i.Application, i.DurationSeconds, i.Settings)).ToList());
            playlist.PublishedRevision = playlist.DraftRevision;
            playlist.PublishedAt = clock.GetUtcNow();
            playlist.PublishedBy = access.AccountId;
            return Task.FromResult(PlaylistOutcome.Done);
        }, touchesDraft: false, cancellationToken).ConfigureAwait(false);
        if (outcome == PlaylistOutcome.Done)
        {
            foreach (var publication in publications)
            {
                await publication.PublishedAsync(id, cancellationToken).ConfigureAwait(false);
            }
        }

        return outcome;
    }

    /// <summary>Refused while a screen shows the playlist (rule 11).</summary>
    public async Task<PlaylistOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await db.Playlists.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return PlaylistOutcome.NotFound;
        }

        if ((await ScreensAsync(id, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return PlaylistOutcome.InUse;
        }

        db.Playlists.Remove(playlist);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return PlaylistOutcome.Done;
    }

    public async Task<IReadOnlyList<PlaylistScreen>> ScreensAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var screens = new List<PlaylistScreen>();
        foreach (var usage in usages)
        {
            screens.AddRange(await usage.ScreensAsync(id, cancellationToken).ConfigureAwait(false));
        }

        return screens.DistinctBy(s => s.Id).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static PlaylistState StateOf(Playlist playlist) => playlist.PublishedRevision switch
    {
        null => PlaylistState.NeverPublished,
        var published when published == playlist.DraftRevision => PlaylistState.Published,
        _ => PlaylistState.ToPublish,
    };

    private static PlaylistOutcome? Check(string? name, out string trimmed)
    {
        trimmed = name?.Trim() ?? "";
        return trimmed.Length == 0 ? PlaylistOutcome.NameMissing
            : trimmed.Length > Playlist.NameMaxLength ? PlaylistOutcome.NameTooLong
            : null;
    }
}
