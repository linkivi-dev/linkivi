using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Playlists;

/// <summary>The contents of a playlist's draft: add images, move, remove, change a duration (spec listes.md, rules 1 to 4).</summary>
internal sealed class PlaylistEditor(PlaylistsDbContext db, PlaylistChanges changes, IMediaLibrary library, IOrganizationDirectory organizations)
{
    /// <summary>Each image becomes an Image content at the end, in the order given, with the organization's default duration.</summary>
    public async Task<PlaylistOutcome> AddImagesAsync(Guid id, uint version, IReadOnlyList<Guid> mediaIds, CancellationToken cancellationToken = default)
    {
        var media = await library.FindAsync(mediaIds, cancellationToken).ConfigureAwait(false);
        var chosen = mediaIds.Where(media.ContainsKey).ToList();
        if (chosen.Count == 0)
        {
            return PlaylistOutcome.NothingChosen;
        }

        var seconds = (await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10;
        return await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            foreach (var mediaId in chosen)
            {
                var item = new PlaylistItem
                {
                    Id = Guid.CreateVersion7(),
                    PlaylistId = playlist.Id,
                    Application = Applications.Image,
                    DurationSeconds = Math.Clamp(seconds, Applications.MinSeconds, Applications.MaxSeconds),
                    Settings = Applications.ImageSettings(mediaId),
                };
                db.Items.Add(item);
                items.Add(item);
            }

            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>One step up (<paramref name="up"/>) or down; nothing moves past the ends.</summary>
    public Task<PlaylistOutcome> MoveAsync(Guid id, Guid itemId, uint version, bool up, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            var index = items.FindIndex(i => i.Id == itemId);
            var other = up ? index - 1 : index + 1;
            if (index < 0 || other < 0 || other >= items.Count)
            {
                return Task.FromResult(index < 0 ? PlaylistOutcome.NotFound : PlaylistOutcome.Changed);
            }

            (items[index], items[other]) = (items[other], items[index]);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

    public Task<PlaylistOutcome> RemoveAsync(Guid id, Guid itemId, uint version, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            items.Remove(item);
            db.Items.Remove(item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

    /// <summary>From 1 second to 60 minutes (rule 2); anything else is refused and nothing is saved.</summary>
    public Task<PlaylistOutcome> SetDurationAsync(Guid id, Guid itemId, uint version, int? minutes, int? seconds, CancellationToken cancellationToken = default)
    {
        if (minutes is not (>= 0 and <= 60) || seconds is not (>= 0 and <= 59)
            || (minutes * 60) + seconds is not (>= Applications.MinSeconds and <= Applications.MaxSeconds))
        {
            return Task.FromResult(PlaylistOutcome.DurationInvalid);
        }

        return changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            item.DurationSeconds = (minutes.Value * 60) + seconds.Value;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);
    }
}
