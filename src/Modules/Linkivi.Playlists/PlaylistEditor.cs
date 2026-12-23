using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The contents of a playlist's draft: add an image or a video, change it, set it, move, remove (spec listes.md, rules 1 to 4; applications.md).</summary>
internal sealed class PlaylistEditor(PlaylistsDbContext db, PlaylistChanges changes, IMediaLibrary library, IOrganizationDirectory organizations)
{
    /// <summary>
    /// The media becomes an Image or Video content with the default settings (applications.md, rules 1 to 4): an image
    /// lasts the organization's default duration, a video its whole length (60 minutes at most). It goes at
    /// <paramref name="position"/> (from 0), or at the end when it is null or past the end. An application the organization
    /// turned off adds nothing (rule 17).
    /// </summary>
    public async Task<PlaylistOutcome> AddMediaAsync(
        Guid id, uint version, MediaType type, Guid? mediaId, int? position = null, CancellationToken cancellationToken = default)
    {
        if (await db.DisabledApplications.AnyAsync(d => d.Application == Applications.Of(type), cancellationToken).ConfigureAwait(false))
        {
            return PlaylistOutcome.NotFound;
        }

        if (await ReadyAsync(mediaId, type, cancellationToken).ConfigureAwait(false) is not ({ } found, var length))
        {
            return PlaylistOutcome.NothingChosen;
        }

        var seconds = (await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10;
        var settings = new ContentSettings { MediaId = found };
        return await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            var item = new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                Application = Applications.Of(type),
                DurationSeconds = type == MediaType.Video
                    ? settings.VideoSeconds(length)
                    : Math.Clamp(seconds, Applications.MinSeconds, Applications.MaxSeconds),
                Settings = Applications.Write(settings),
            };
            db.Items.Add(item);
            items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// « Change image… »: the content shows another media of its type and keeps its settings; a video's extract
    /// goes back to the whole new video (rule 10).
    /// </summary>
    public async Task<PlaylistOutcome> ReplaceMediaAsync(Guid id, Guid itemId, uint version, Guid? mediaId, CancellationToken cancellationToken = default)
    {
        return await changes.ApplyAsync(id, version, async (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item || Applications.Read(item.Application, item.Settings) is not { } settings)
            {
                return PlaylistOutcome.NotFound;
            }

            var video = item.Application == Applications.Video;
            if (await ReadyAsync(mediaId, video ? MediaType.Video : MediaType.Image, cancellationToken).ConfigureAwait(false) is not ({ } found, var length))
            {
                return PlaylistOutcome.NothingChosen;
            }

            var changed = settings with { MediaId = found };
            if (video)
            {
                changed = changed with { Start = null, End = Math.Min(length, Applications.MaxSeconds / changed.Plays) };
                changed = changed with { End = changed.End == length ? null : changed.End };
                item.DurationSeconds = changed.VideoSeconds(length);
            }

            item.Settings = Applications.Write(changed);
            return PlaylistOutcome.Done;
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The settings read and checked by <see cref="ContentForm"/>, and the duration that goes with them. Those of a file whose copy got ready
    /// meanwhile are kept, and the copy takes its place again right after (rule 135).
    /// </summary>
    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid itemId, uint version, ContentSettings settings, int seconds, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, async (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item || Applications.MediaOf(item.Application, item.Settings) is not { } held
                || (held != settings.MediaId && !await db.PickedFiles.AnyAsync(f => f.Id == settings.MediaId && f.MediaId == held, cancellationToken).ConfigureAwait(false)))
            {
                return PlaylistOutcome.NotFound;
            }

            item.Settings = Applications.Write(settings);
            item.DurationSeconds = seconds;
            return PlaylistOutcome.Done;
        }, cancellationToken: cancellationToken);

    /// <summary>The duration of an image or a composition changed in its row (listes.md, rule 2).</summary>
    public Task<PlaylistOutcome> SetDurationAsync(Guid id, Guid itemId, uint version, int seconds, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item || item.Application == Applications.Video || Applications.IsSlideshow(item.Application))
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            item.DurationSeconds = seconds;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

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

    /// <summary>The media when it can be shown, or the file being prepared (applications.md, rule 135), and the length of a video, 0 until it is known.</summary>
    private async Task<(Guid? Media, int Length)> ReadyAsync(Guid? mediaId, MediaType type, CancellationToken cancellationToken)
    {
        if (mediaId is not { } wanted)
        {
            return (null, 0);
        }

        var media = await library.FindAsync([wanted], cancellationToken).ConfigureAwait(false);
        return media.TryGetValue(wanted, out var found) ? (found.Type == type && found.Ready ? found.Id : null, Applications.LengthOf(found.Duration))
            : (await Picked.PickedFile.PlaceholdersAsync(db, [wanted], type, cancellationToken).ConfigureAwait(false)).Contains(wanted) ? (wanted, 0)
            : (null, 0);
    }
}
