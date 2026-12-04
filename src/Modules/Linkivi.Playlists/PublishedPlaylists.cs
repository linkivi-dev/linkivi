using Linkivi.Accounts.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The playlists as the screens read and publish them (spec listes.md, rules 6 and 7; ecrans.md, rule 17).</summary>
internal sealed class PublishedPlaylists(PlaylistsDbContext db, PlaylistChanges changes, ISignedInPerson person, TimeProvider clock) : IPublishedPlaylists, IPlaylistPublisher
{
    public async Task<IReadOnlyList<PlaylistSummary>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Playlists.OrderBy(p => p.Name).ThenBy(p => p.CreatedAt)
            .Select(p => new PlaylistSummary(p.Id, p.Name, p.PublishedRevision, p.PublishedRevision != p.DraftRevision))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<PublishedPlaylist?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var playlist = await db.Playlists.AsNoTracking()
            .Where(p => p.Id == id && p.PublishedRevision != null)
            .Select(p => new { p.Name, Revision = p.PublishedRevision!.Value, p.PublishedContent })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return playlist is null
            ? null
            : new PublishedPlaylist(id, playlist.Name, playlist.Revision, Applications.Deserialize(playlist.PublishedContent)
                .Select(Content)
                .ToList());
    }

    private static PublishedContent Content(PublishedItem item)
    {
        if (Applications.ReadComposition(item.Application, item.Settings) is { } composition)
        {
            return new PublishedContent(item.Application, item.DurationSeconds, null, ContentLook.Default)
            {
                Page = Applications.Write(composition.Doc),
                Media = composition.Doc.Media().ToList(),
            };
        }

        return new PublishedContent(item.Application, item.DurationSeconds, Applications.MediaOf(item.Application, item.Settings), LookOf(item));
    }

    private static ContentLook LookOf(PublishedItem item)
    {
        if (Applications.Read(item.Application, item.Settings) is not { } settings)
        {
            return ContentLook.Default;
        }

        var background = settings.BackgroundFor(item.Application);
        return new ContentLook(
            settings.Fit,
            background == ContentSettings.Color ? settings.BackgroundColor ?? ContentSettings.Black : background,
            settings.FocusX,
            settings.FocusY,
            settings.Motion,
            settings.Start ?? 0,
            settings.End,
            settings.Volume,
            settings.From,
            settings.To);
    }

    /// <summary>
    /// The draft of each playlist that changed becomes its published version; the others stay as they are.
    /// The screens are already saved when this runs: a draft changed meanwhile is read again and frozen as it now is.
    /// </summary>
    public async Task PublishAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await FreezeAsync(playlistIds, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task FreezeAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken)
    {
        var playlists = await db.Playlists.Where(p => playlistIds.Contains(p.Id) && p.PublishedRevision != p.DraftRevision)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (playlists.Count == 0)
        {
            return;
        }

        var ids = playlists.Select(p => p.Id).ToList();
        var items = (await db.Items.Where(i => ids.Contains(i.PlaylistId)).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToLookup(i => i.PlaylistId);
        var used = items.SelectMany(g => g).Select(i => Applications.CompositionOf(i.Application, i.Settings)).OfType<Guid>().Distinct().ToList();
        var compositions = await db.Library.AsNoTracking().Where(c => used.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        foreach (var playlist in playlists)
        {
            playlist.PublishedContent = Applications.Serialize(items[playlist.Id].Select(i => Frozen(i, compositions)).OfType<PublishedItem>().ToList());
            playlist.PublishedRevision = playlist.DraftRevision;
            playlist.PublishedAt = now;
            playlist.PublishedBy = person.Account?.Id;
            await changes.KeepMediaLinksAsync(playlist, items[playlist.Id].ToList(), cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A content as published: a composition with its name and page as they are now (compositions.md, rule 27); null when it is gone.</summary>
    private static PublishedItem? Frozen(PlaylistItem item, Dictionary<Guid, Compositions.SavedComposition> compositions)
    {
        if (Applications.CompositionOf(item.Application, item.Settings) is not { } id)
        {
            return new PublishedItem(item.Application, item.DurationSeconds, item.Settings);
        }

        return compositions.TryGetValue(id, out var composition)
            ? new PublishedItem(item.Application, item.DurationSeconds, Applications.Write(new Compositions.CompositionSettings
            {
                CompositionId = id,
                Name = composition.Name,
                Doc = Applications.ReadDocument(composition.Document),
            }))
            : null;
    }
}
