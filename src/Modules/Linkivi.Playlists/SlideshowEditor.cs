using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The slideshows of a playlist's draft: add one with its media, add media to it, set it (spec applications.md, rules 33 to 43).</summary>
internal sealed class SlideshowEditor(PlaylistsDbContext db, PlaylistChanges changes, IMediaLibrary library, IOrganizationDirectory organizations)
{
    /// <summary>
    /// The media chosen, in the order of the clicks, become a Diaporama images or Diaporama vidéos content with the default settings (rules 33 to 36):
    /// each image lasts the organization's default duration, each video is played whole. It goes at <paramref name="position"/> (from 0),
    /// or at the end. An application the organization turned off adds nothing (rule 17).
    /// </summary>
    public async Task<PlaylistOutcome> AddAsync(
        Guid id, uint version, MediaType type, IReadOnlyList<Guid> mediaIds, string name, int? position = null, CancellationToken cancellationToken = default)
    {
        var application = Applications.SlidesOf(type);
        if (await db.DisabledApplications.AnyAsync(d => d.Application == application, cancellationToken).ConfigureAwait(false))
        {
            return PlaylistOutcome.NotFound;
        }

        var usable = await UsableAsync(mediaIds, type, cancellationToken).ConfigureAwait(false);
        var chosen = mediaIds.Distinct().Where(usable.ContainsKey).ToList();
        if (chosen.Count == 0)
        {
            return PlaylistOutcome.NothingChosen;
        }

        var seconds = (await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10;
        var settings = new SlideshowSettings
        {
            Media = chosen.Take(SlideshowSettings.MaxMedia).Select(m => Whole(m, type, usable[m])).ToList(),
            SecondsPerImage = Math.Clamp(seconds, Applications.MinSeconds, Applications.MaxSeconds),
            Name = name.Trim().Length == 0 ? null : name.Trim()[..Math.Min(name.Trim().Length, ContentSettings.NameMaxLength)],
        };
        var total = settings.TotalSeconds(application);
        if (total > Applications.MaxSeconds)
        {
            return PlaylistOutcome.TooLong;
        }

        return await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            var item = new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                Application = application,
                DurationSeconds = total,
                Settings = Applications.Write(settings),
            };
            db.Items.Add(item);
            items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>« Ajouter » in the window of a slideshow: the media not already in it join at its end, whole (rule 34).</summary>
    public async Task<PlaylistOutcome> AppendAsync(Guid id, Guid itemId, uint version, IReadOnlyList<Guid> mediaIds, CancellationToken cancellationToken = default) =>
        await changes.ApplyAsync(id, version, async (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item || Applications.ReadSlideshow(item.Application, item.Settings) is not { } settings)
            {
                return PlaylistOutcome.NotFound;
            }

            var type = Applications.TypeOf(item.Application);
            var usable = await UsableAsync(mediaIds, type, cancellationToken).ConfigureAwait(false);
            var known = settings.Media.Select(m => m.MediaId).ToHashSet();
            var added = mediaIds.Distinct().Where(m => usable.ContainsKey(m) && !known.Contains(m)).Select(m => Whole(m, type, usable[m])).ToList();
            if (added.Count == 0)
            {
                return PlaylistOutcome.NothingChosen;
            }

            var changed = settings with { Media = [.. settings.Media, .. added] };
            if (changed.Media.Count > SlideshowSettings.MaxMedia || changed.TotalSeconds(item.Application) > Applications.MaxSeconds)
            {
                return PlaylistOutcome.TooLong;
            }

            item.Settings = Applications.Write(changed);
            item.DurationSeconds = changed.TotalSeconds(item.Application);
            return PlaylistOutcome.Done;
        }, cancellationToken: cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// « Changer d'image… » or « Changer de vidéo… » on a media of a slideshow: the media chosen takes its place with its settings; the extract
    /// of a video goes back to the whole new video (applications.md, rules 10 and 40 bis). A media already in the slideshow changes nothing.
    /// </summary>
    public async Task<PlaylistOutcome> ReplaceAsync(Guid id, Guid itemId, uint version, Guid replaced, Guid? chosen, CancellationToken cancellationToken = default)
    {
        if (chosen is not { } mediaId)
        {
            return PlaylistOutcome.NothingChosen;
        }

        return await changes.ApplyAsync(id, version, async (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item || Applications.ReadSlideshow(item.Application, item.Settings) is not { } settings
                || settings.Media.FirstOrDefault(m => m.MediaId == replaced) is not { } old)
            {
                return PlaylistOutcome.NotFound;
            }

            var type = Applications.TypeOf(item.Application);
            var usable = await UsableAsync([mediaId], type, cancellationToken).ConfigureAwait(false);
            if (!usable.TryGetValue(mediaId, out var length))
            {
                return PlaylistOutcome.NothingChosen;
            }

            if (settings.Media.Any(m => m.MediaId == mediaId))
            {
                return PlaylistOutcome.Done;
            }

            var whole = Whole(mediaId, type, length);
            var media = old with { MediaId = mediaId, Start = whole.Start, End = whole.End, Seconds = whole.Seconds };
            var changed = settings with { Media = settings.Media.Select(m => m.MediaId == replaced ? media : m).ToList() };
            if (changed.TotalSeconds(item.Application) > Applications.MaxSeconds)
            {
                return PlaylistOutcome.TooLong;
            }

            item.Settings = Applications.Write(changed);
            item.DurationSeconds = changed.TotalSeconds(item.Application);
            return PlaylistOutcome.Done;
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The settings read and checked by <see cref="SlideshowForm"/>, and the length that goes with them.</summary>
    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid itemId, uint version, SlideshowSettings settings, int seconds, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { } item || !Applications.IsSlideshow(item.Application))
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            item.Settings = Applications.Write(settings);
            item.DurationSeconds = seconds;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

    /// <summary>
    /// The media of this type that exist and are ready, with the length of each video in seconds (0 for an image), and the files being prepared
    /// (0 too; rule 135).
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, int>> UsableAsync(IEnumerable<Guid> mediaIds, MediaType type, CancellationToken cancellationToken = default)
    {
        var found = await library.FindAsync(mediaIds, cancellationToken).ConfigureAwait(false);
        var usable = found.Values.Where(m => m.Type == type && m.Ready).ToDictionary(m => m.Id, m => type == MediaType.Video ? Applications.LengthOf(m.Duration) : 0);
        foreach (var waiting in await Picked.PickedFile.PlaceholdersAsync(db, mediaIds.Where(m => !found.ContainsKey(m)), type, cancellationToken).ConfigureAwait(false))
        {
            usable[waiting] = 0;
        }

        return usable;
    }

    private static SlideshowMedia Whole(Guid media, MediaType type, int length)
    {
        if (type != MediaType.Video || length == 0)
        {
            return new SlideshowMedia(media);
        }

        var (start, end) = new SlideshowMedia(media).ExtractOf(length);
        return new SlideshowMedia(media, Seconds: end - start);
    }
}
