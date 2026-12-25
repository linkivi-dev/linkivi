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
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await ApplyOnceAsync(id, version, change, touchesDraft, cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                if (attempt == 5)
                {
                    return PlaylistOutcome.Changed;
                }
            }
        }
    }

    /// <summary>Asked again when the playlist moved while it was being saved: a copy that got ready refuses nothing (applications.md, rule 135), someone's change does.</summary>
    private async Task<PlaylistOutcome> ApplyOnceAsync(Guid id, uint version, Change change, bool touchesDraft, CancellationToken cancellationToken)
    {
        if (await db.Playlists.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return PlaylistOutcome.NotFound;
        }

        if (!playlist.IsAt(version))
        {
            // Asked again in the same request, the change must read the playlist as it is then, not this copy.
            db.ChangeTracker.Clear();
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

        playlist.CopiedVersions = [];
        playlist.UpdatedAt = clock.GetUtcNow();
        await KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await journal.RecordAsync(new Activity(ActivityKind.PlaylistChanged, playlist.Name, playlist.Id), cancellationToken).ConfigureAwait(false);
        return PlaylistOutcome.Done;
    }

    /// <summary>
    /// Takes the contents of an application that match out of every playlist, which then waits for « Publier »: what they show is being
    /// deleted. Saved with the next change.
    /// </summary>
    public async Task TakeOutAsync(string application, Func<PlaylistItem, bool> matches, CancellationToken cancellationToken)
    {
        var gone = (await db.Items.Where(i => i.Application == application).ToListAsync(cancellationToken).ConfigureAwait(false)).Where(matches).ToList();
        var lists = gone.Select(i => i.PlaylistId).Distinct().ToList();
        db.Items.RemoveRange(gone);
        foreach (var playlist in await db.Playlists.Where(p => lists.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var kept = await db.Items.Where(i => i.PlaylistId == playlist.Id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
            kept = kept.Except(gone).ToList();
            for (var position = 0; position < kept.Count; position++)
            {
                kept[position].Position = position;
            }

            playlist.DraftRevision++;
            playlist.UpdatedAt = clock.GetUtcNow();
            await KeepMediaLinksAsync(playlist, kept, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The media of the draft and of the published version, read by <see cref="PlaylistMediaUsage"/>; saved with the next change.</summary>
    public async Task KeepMediaLinksAsync(Playlist playlist, List<PlaylistItem> items, CancellationToken cancellationToken)
    {
        var used = items.SelectMany(i => Applications.MediaUsedBy(i.Application, i.Settings))
            .Concat(Applications.Deserialize(playlist.PublishedContent).SelectMany(p => Applications.MediaUsedBy(p.Application, p.Settings)))
            .ToHashSet();
        var links = await db.MediaLinks.Where(l => l.PlaylistId == playlist.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.MediaLinks.RemoveRange(links.Where(l => !used.Contains(l.MediaId)));
        db.MediaLinks.AddRange(used.Where(m => links.All(l => l.MediaId != m)).Select(m => new PlaylistMediaLink { PlaylistId = playlist.Id, MediaId = m }));
    }
}
