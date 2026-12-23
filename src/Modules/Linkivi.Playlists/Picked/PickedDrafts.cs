using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Picked;

/// <summary>What copies change in the drafts: media replaced (with the length of a video), pages of a design gone, pages added after the others of their design.</summary>
internal sealed class PickedChange
{
    public Dictionary<Guid, (Guid Media, int Length)> Replaced { get; } = [];

    /// <summary>What stood for a file until its first copy: putting the copy in its place undoes nothing someone is setting (rule 135).</summary>
    public HashSet<Guid> Waited { get; } = [];

    public HashSet<Guid> Removed { get; } = [];

    public List<(IReadOnlySet<Guid> Design, IReadOnlyList<Guid> Pages)> Added { get; } = [];
}

/// <summary>Puts the copies in the Image, Vidéo and Diaporama contents of every draft that shows their file (applications.md, rules 135 and 136); saved by the caller.</summary>
internal sealed class PickedDrafts(PlaylistsDbContext db, PlaylistChanges changes)
{
    public async Task ApplyAsync(PickedChange change, CancellationToken cancellationToken)
    {
        var touched = change.Replaced.Keys.Concat(change.Removed).Concat(change.Added.SelectMany(a => a.Design)).ToHashSet();
        var ids = await db.MediaLinks.Where(l => touched.Contains(l.MediaId)).Select(l => l.PlaylistId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var playlist in await db.Playlists.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var items = await db.Items.Where(i => i.PlaylistId == playlist.Id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
            var shown = items.SelectMany(i => Applications.MediaUsedBy(i.Application, i.Settings)).Where(touched.Contains).ToHashSet();
            var changed = false;
            foreach (var item in items)
            {
                changed |= Content(item, change) || Slideshow(item, change);
            }

            if (changed)
            {
                var filled = shown.All(m => change.Waited.Contains(m) && !change.Removed.Contains(m) && !change.Added.Any(a => a.Design.Contains(m)));
                playlist.CopiedVersions = !filled ? [] : playlist.CopiedRevision == playlist.DraftRevision ? [.. playlist.CopiedVersions, playlist.Version] : [playlist.Version];
                playlist.DraftRevision++;
                playlist.CopiedRevision = playlist.DraftRevision;
                await changes.KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>An Image or a Vidéo: its settings stay, and its extract while the new video still holds it.</summary>
    private static bool Content(PlaylistItem item, PickedChange change)
    {
        if (Applications.Read(item.Application, item.Settings) is not { } settings || !change.Replaced.TryGetValue(settings.MediaId, out var to) || to.Media == settings.MediaId)
        {
            return false;
        }

        settings = settings with { MediaId = to.Media };
        if (item.Application == Applications.Video)
        {
            settings = settings.End > to.Length || settings.Start >= to.Length ? settings with { Start = null, End = null } : settings;
            if (settings.VideoSeconds(to.Length) > Applications.MaxSeconds)
            {
                settings = settings with { End = (settings.Start ?? 0) + (Applications.MaxSeconds / settings.Plays) };
            }

            item.DurationSeconds = settings.VideoSeconds(to.Length);
        }

        item.Settings = Applications.Write(settings);
        return true;
    }

    private static bool Slideshow(PlaylistItem item, PickedChange change)
    {
        if (Applications.ReadSlideshow(item.Application, item.Settings) is not { } slides)
        {
            return false;
        }

        var media = slides.Media.ToList();
        for (var i = 0; i < media.Count; i++)
        {
            if (change.Replaced.TryGetValue(media[i].MediaId, out var to) && to.Media != media[i].MediaId)
            {
                var others = slides with { Media = media.Where((_, at) => at != i).ToList() };
                media[i] = Replaced(media[i], to, Applications.MaxSeconds - others.TotalSeconds(item.Application));
            }
        }

        if (media.Any(m => !change.Removed.Contains(m.MediaId)))
        {
            media.RemoveAll(m => change.Removed.Contains(m.MediaId));
        }

        foreach (var (design, pages) in item.Application == Applications.ImageSlides ? change.Added : [])
        {
            var after = media.FindLastIndex(m => design.Contains(m.MediaId));
            foreach (var page in after < 0 ? [] : pages.Where(p => media.All(m => m.MediaId != p)))
            {
                var longer = slides with { Media = [.. media, new SlideshowMedia(page)] };
                if (longer.Media.Count <= SlideshowSettings.MaxMedia && longer.TotalSeconds(item.Application) <= Applications.MaxSeconds)
                {
                    media.Insert(++after, new SlideshowMedia(page));
                }
            }
        }

        media = media.DistinctBy(m => m.MediaId).ToList();
        if (media.SequenceEqual(slides.Media))
        {
            return false;
        }

        var changed = slides with { Media = media };
        item.Settings = Applications.Write(changed);
        item.DurationSeconds = changed.TotalSeconds(item.Application);
        return true;
    }

    /// <summary>
    /// A video keeps its extract while the new one holds it, otherwise it plays whole; an update never takes the slideshow over 60 minutes: it
    /// then keeps the length it had.
    /// </summary>
    private static SlideshowMedia Replaced(SlideshowMedia media, (Guid Media, int Length) to, int room)
    {
        if (to.Length == 0)
        {
            return media with { MediaId = to.Media };
        }

        var kept = media.End > to.Length || media.Start >= to.Length ? media with { Start = null, End = null } : media;
        var (start, end) = kept.ExtractOf(to.Length);
        if (media.Seconds > 0 && (end - start) * media.Plays > room)
        {
            end = Math.Min(end, start + media.Seconds);
        }

        return kept with { MediaId = to.Media, End = end == to.Length ? null : end, Seconds = end - start };
    }
}
