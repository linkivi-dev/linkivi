using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// One change of a playlist, refused when someone changed it since the page was shown (rule 10). The
/// contents are renumbered, the draft revision raised and the media links kept for <see cref="PlaylistMediaUsage"/>.
/// </summary>
internal sealed class PlaylistChanges(PlaylistsDbContext db, PlaylistAccess access, IActivityJournal journal, TimeProvider clock)
{
    public delegate Task<PlaylistOutcome> Change(Playlist playlist, List<PlaylistItem> items);

    /// <summary>A change that does not touch what screens show (the name) leaves <paramref name="touchesDraft"/> false: nothing waits for publication.</summary>
    public async Task<PlaylistOutcome> ApplyAsync(Guid id, uint version, Change change, bool touchesDraft = true, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await db.Playlists.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return PlaylistOutcome.NotFound;
        }

        if (playlist.Version != version)
        {
            return PlaylistOutcome.Changed;
        }

        var items = await db.Items.Where(i => i.PlaylistId == id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
        var outcome = await change(playlist, items).ConfigureAwait(false);
        if (outcome != PlaylistOutcome.Done)
        {
            db.ChangeTracker.Clear();
            return outcome;
        }

        for (var position = 0; position < items.Count; position++)
        {
            items[position].Position = position;
        }

        if (touchesDraft)
        {
            playlist.DraftRevision++;
        }

        playlist.UpdatedAt = clock.GetUtcNow();
        await KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return PlaylistOutcome.Changed;
        }

        await journal.RecordAsync(new Activity(ActivityKind.PlaylistChanged, playlist.Name, playlist.Id), cancellationToken).ConfigureAwait(false);
        return PlaylistOutcome.Done;
    }

    /// <summary>The media of the draft and of the published version, read by <see cref="PlaylistMediaUsage"/>; saved with the next change.</summary>
    public async Task KeepMediaLinksAsync(Playlist playlist, List<PlaylistItem> items, CancellationToken cancellationToken)
    {
        var used = items.Select(i => Applications.MediaOf(i.Application, i.Settings))
            .Concat(Applications.Deserialize(playlist.PublishedContent).Select(p => Applications.MediaOf(p.Application, p.Settings)))
            .OfType<Guid>()
            .ToHashSet();
        var links = await db.MediaLinks.Where(l => l.PlaylistId == playlist.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.MediaLinks.RemoveRange(links.Where(l => !used.Contains(l.MediaId)));
        db.MediaLinks.AddRange(used.Where(m => links.All(l => l.MediaId != m)).Select(m => new PlaylistMediaLink { PlaylistId = playlist.Id, MediaId = m }));
    }
}
