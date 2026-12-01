using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Playlists;

/// <summary>The contents of a playlist's draft: add images and videos, move, remove, change a duration (spec listes.md, rules 1 to 4).</summary>
internal sealed class PlaylistEditor(PlaylistsDbContext db, PlaylistChanges changes, IMediaLibrary library, IOrganizationDirectory organizations)
{
    /// <summary>
    /// Each media of <paramref name="type"/> becomes an Image or Video content, in the order given (rule 3):
    /// an image lasts the organization's default duration, a video its whole length. They go at
    /// <paramref name="position"/> (from 0), or at the end when it is null or past the end.
    /// </summary>
    public async Task<PlaylistOutcome> AddMediaAsync(
        Guid id, uint version, MediaType type, IReadOnlyList<Guid> mediaIds, int? position = null, CancellationToken cancellationToken = default)
    {
        var media = await library.FindAsync(mediaIds, cancellationToken).ConfigureAwait(false);
        var chosen = mediaIds.Where(m => media.TryGetValue(m, out var found) && found.Type == type && found.Ready).Select(m => media[m]).ToList();
        if (chosen.Count == 0)
        {
            return PlaylistOutcome.NothingChosen;
        }

        var seconds = (await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10;
        return await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            var at = Math.Clamp(position ?? items.Count, 0, items.Count);
            foreach (var found in chosen)
            {
                var item = new PlaylistItem
                {
                    Id = Guid.CreateVersion7(),
                    PlaylistId = playlist.Id,
                    Application = Applications.Of(type),
                    DurationSeconds = type == MediaType.Video
                        ? Applications.SecondsOf(found)
                        : Math.Clamp(seconds, Applications.MinSeconds, Applications.MaxSeconds),
                    Settings = Applications.MediaSettings(found.Id),
                };
                db.Items.Add(item);
                items.Insert(at++, item);
            }

            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The content goes to <paramref name="position"/> (from 0, kept within the list) and the others close up (rule 4).</summary>
    public Task<PlaylistOutcome> MoveToAsync(Guid id, Guid itemId, uint version, int position, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            items.Remove(item);
            items.Insert(Math.Clamp(position, 0, items.Count), item);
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

    /// <summary>
    /// From 1 second to 60 minutes, or for a video to its whole length (rule 2); anything else is
    /// refused and nothing is saved.
    /// </summary>
    public Task<PlaylistOutcome> SetDurationAsync(Guid id, Guid itemId, uint version, int? seconds, CancellationToken cancellationToken = default)
    {
        if (seconds is not (>= Applications.MinSeconds and <= Media.Contracts.ImportLimits.MaxVideoSeconds))
        {
            return Task.FromResult(PlaylistOutcome.DurationInvalid);
        }

        return changes.ApplyAsync(id, version, async (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item)
            {
                return PlaylistOutcome.NotFound;
            }

            if (seconds > await MaxSecondsAsync(item, cancellationToken).ConfigureAwait(false))
            {
                return PlaylistOutcome.DurationInvalid;
            }

            item.DurationSeconds = seconds.Value;
            return PlaylistOutcome.Done;
        }, cancellationToken: cancellationToken);
    }

    private async Task<int> MaxSecondsAsync(PlaylistItem item, CancellationToken cancellationToken)
    {
        if (item.Application != Applications.Video || Applications.MediaOf(item.Application, item.Settings) is not { } mediaId)
        {
            return Applications.MaxSeconds;
        }

        var media = await library.FindAsync([mediaId], cancellationToken).ConfigureAwait(false);
        return media.TryGetValue(mediaId, out var video) ? Applications.SecondsOf(video) : Applications.MaxSeconds;
    }
}
