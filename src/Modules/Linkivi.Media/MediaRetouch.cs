using Linkivi.Media.Contracts;
using Linkivi.Media.Images;
using Linkivi.Media.Storage;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

internal enum RetouchOutcome
{
    Done,
    NotFound,
    NotRetouchable,
    Unreadable,
    NoOriginal,

    /// <summary>The image would go past the space of the offer (facturation.md, rule 2).</summary>
    LibraryFull,

    /// <summary>A copy would go past the number of media of the offer.</summary>
    MediaLimit,
}

/// <summary>
/// Retouching an image (spec medias.md, rule 14). « Enregistrer » makes a new media that takes the place of the
/// image in the drafts of the playlists, the screens showing it once published; the image first imported is
/// kept, hidden, so that « Revenir à l'original » brings it back. « Enregistrer une copie » adds a media and
/// changes nothing else.
/// </summary>
internal sealed class MediaRetouch(
    MediaDbContext db, MediaAccess access, IMediaStorage storage, IEnumerable<IMediaUsage> usages, MediaService media, MediaQuota quota,
    IActivityJournal journal, TimeProvider clock)
{
    public async Task<(RetouchOutcome Outcome, Guid? Id)> SaveAsync(
        Guid id, Retouch retouch, string? copyName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(retouch);
        access.DemandEdit();
        if (await db.Items.SingleOrDefaultAsync(i => i.Id == id && i.ReplacedById == null, cancellationToken).ConfigureAwait(false) is not { } item)
        {
            return (RetouchOutcome.NotFound, null);
        }

        if (item.Kind != MediaKind.Image || item.State != MediaState.Ready || item.ContentType == "image/gif")
        {
            return (RetouchOutcome.NotRetouchable, null);
        }

        byte[] original;
        await using (var file = storage.OpenRead(StorageKeys.File(item.OrganizationId, item.Id, item.Extension)))
        {
            if (file is null)
            {
                return (RetouchOutcome.Unreadable, null);
            }

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            original = buffer.ToArray();
        }

        if (ImageRetouch.Apply(original, retouch) is not { } retouched || ImageInspector.Inspect(retouched).Image is not { } image)
        {
            return (RetouchOutcome.Unreadable, null);
        }

        using var gate = await quota.EnterAsync(cancellationToken).ConfigureAwait(false);
        var use = await quota.UseAsync(cancellationToken).ConfigureAwait(false);
        switch (use.Refusal(retouched.Length, counted: copyName is not null))
        {
            case ImportRefusal.LibraryFull:
                return (RetouchOutcome.LibraryFull, null);
            case ImportRefusal.MediaLimit:
                return (RetouchOutcome.MediaLimit, null);
        }

        var name = copyName?.Trim() is { Length: > 0 } given ? given[..Math.Min(given.Length, MediaItem.NameMaxLength)] : item.Name;
        var created = await AddAsync(item, name, image, retouched, copyName is null ? item.OriginalId ?? item.Id : null, cancellationToken).ConfigureAwait(false);
        if (copyName is null)
        {
            await TakePlaceAsync(item, created, cancellationToken).ConfigureAwait(false);
        }

        await journal.RecordAsync(new Activity(ActivityKind.MediaRetouched, item.Name, created.Id, [created.Id]), cancellationToken).ConfigureAwait(false);
        return (RetouchOutcome.Done, created.Id);
    }

    /// <summary>The image first imported takes back the place of its retouched version.</summary>
    public async Task<(RetouchOutcome Outcome, Guid? Id)> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await db.Items.SingleOrDefaultAsync(i => i.Id == id && i.ReplacedById == null, cancellationToken).ConfigureAwait(false) is not { } item)
        {
            return (RetouchOutcome.NotFound, null);
        }

        if (item.OriginalId is not { } originalId
            || await db.Items.SingleOrDefaultAsync(i => i.Id == originalId, cancellationToken).ConfigureAwait(false) is not { } original)
        {
            return (RetouchOutcome.NoOriginal, null);
        }

        original.ReplacedById = null;
        await TakePlaceAsync(item, original, cancellationToken).ConfigureAwait(false);
        return (RetouchOutcome.Done, original.Id);
    }

    private async Task<MediaItem> AddAsync(MediaItem from, string name, InspectedImage image, byte[] content, Guid? originalId, CancellationToken cancellationToken)
    {
        var created = new MediaItem
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Kind = MediaKind.Image,
            ContentType = from.ContentType,
            Extension = from.Extension,
            Width = image.Width,
            Height = image.Height,
            Size = content.Length,
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = access.AccountId,
            OriginalId = originalId,
        };
        db.Items.Add(created);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await storage.WriteAsync(StorageKeys.File(created.OrganizationId, created.Id, created.Extension), new MemoryStream(content), cancellationToken).ConfigureAwait(false);
        await storage.WriteAsync(StorageKeys.Thumbnail(created.OrganizationId, created.Id), new MemoryStream(image.Thumbnail), cancellationToken).ConfigureAwait(false);
        return created;
    }

    /// <summary>
    /// <paramref name="next"/> is shown instead of <paramref name="item"/>: in the library, and in the drafts of
    /// the playlists. What <paramref name="item"/> hid now hides behind <paramref name="next"/>; a version that is
    /// neither the original nor used by a published playlist is removed.
    /// </summary>
    private async Task TakePlaceAsync(MediaItem item, MediaItem next, CancellationToken cancellationToken)
    {
        item.ReplacedById = next.Id;
        await db.Items.Where(i => i.ReplacedById == item.Id && i.Id != next.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.ReplacedById, next.Id), cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var usage in usages)
        {
            await usage.ReplaceAsync(item.Id, next.Id, cancellationToken).ConfigureAwait(false);
        }

        if (item.Id != next.OriginalId)
        {
            await media.ForgetIfUnusedAsync(item, cancellationToken).ConfigureAwait(false);
        }
    }
}
