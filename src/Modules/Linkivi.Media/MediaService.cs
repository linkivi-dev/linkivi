using Linkivi.Media.Contracts;
using Linkivi.Media.Images;
using Linkivi.Media.Storage;
using Linkivi.Media.Videos;
using Microsoft.EntityFrameworkCore;
using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.Logging;

namespace Linkivi.Media;

internal enum MediaOutcome
{
    Done,
    NotFound,
    Changed,
    NameMissing,
    NameTooLong,
    InUse,
}

public sealed record MediaCard(Guid Id, string Name, int Width, int Height, long Size, MediaKind Kind, MediaState State, int Progress, double? Duration);

public sealed record MediaDetails(
    Guid Id, string Name, string ContentType, int Width, int Height, long Size, DateTimeOffset CreatedAt, Guid CreatedBy, uint Version,
    MediaKind Kind, MediaState State, int Progress, double? Duration, bool HasSound, string? SourceFormat, long? SourceSize, Guid? OriginalId = null)
{
    /// <summary>A still image can be retouched; an animated GIF would lose its animation (rule 14).</summary>
    public bool CanRetouch => Kind == MediaKind.Image && State == MediaState.Ready && ContentType != "image/gif";
}

internal sealed record MediaListing(IReadOnlyList<MediaCard> Cards, int Total, bool More)
{
    /// <summary>All the media of the library, whatever the filters.</summary>
    public int All { get; init; }
}

/// <summary>The media library of the current organization (spec medias.md, rules 1 to 11).</summary>
internal sealed partial class MediaService(
    MediaDbContext db, MediaAccess access, IMediaStorage storage, IEnumerable<IMediaUsage> usages, VideoImporter videos, VideoQueue queue,
    IImportRules rules, IActivityJournal journal, TimeProvider clock, ILogger<MediaService> logger)
{
    public const int MaxFiles = ImportLimits.MaxFiles;
    public const long MaxBytes = ImportLimits.MaxBytes;
    public const int PageSize = 60;

    /// <summary>Twenty files of 25 MB and the rest of the form: what one import may send.</summary>
    public const long MaxRequestBytes = ImportLimits.MaxRequestBytes;

    /// <summary>The media chosen by <paramref name="filter"/>, sorted; « Afficher plus » shows <paramref name="count"/> of them.</summary>
    public async Task<MediaListing> ListAsync(MediaFilter filter, int count = PageSize, bool readyOnly = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        access.DemandView();
        var items = readyOnly ? Library.Where(i => i.State == MediaState.Ready) : Library;
        var all = await items.CountAsync(cancellationToken).ConfigureAwait(false);
        items = await FilteredAsync(items, filter, cancellationToken).ConfigureAwait(false);
        var total = await items.CountAsync(cancellationToken).ConfigureAwait(false);
        var cards = await Sorted(items, filter.Sort)
            .Take(Math.Max(PageSize, count))
            .Select(i => new MediaCard(i.Id, i.Name, i.Width, i.Height, i.Size, i.Kind, i.State, i.Progress, i.Duration))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new MediaListing(cards, total, total > cards.Count) { All = all };
    }

    private async Task<IQueryable<MediaItem>> FilteredAsync(IQueryable<MediaItem> items, MediaFilter filter, CancellationToken cancellationToken)
    {
        if (filter.Only is { } only)
        {
            items = items.Where(i => only.Contains(i.Id));
        }

        if (filter.Except is { Count: > 0 } except)
        {
            items = items.Where(i => !except.Contains(i.Id));
        }

        if (filter.Kind is { } kind)
        {
            items = items.Where(i => i.Kind == kind);
        }

        if (filter.State is { } state)
        {
            items = items.Where(i => i.State == state);
        }

        items = filter.Shape switch
        {
            MediaShape.Landscape => items.Where(i => i.Width > i.Height),
            MediaShape.Portrait => items.Where(i => i.Height > i.Width),
            MediaShape.Square => items.Where(i => i.Width == i.Height),
            _ => items,
        };
        if (filter.AddedDays is { } days)
        {
            var since = clock.GetUtcNow().AddDays(-days);
            items = items.Where(i => i.CreatedAt >= since);
        }

        if (filter.Used is { } used)
        {
            var ids = new List<Guid>();
            foreach (var usage in usages)
            {
                ids.AddRange(await usage.UsedAsync(cancellationToken).ConfigureAwait(false));
            }

            items = used ? items.Where(i => ids.Contains(i.Id)) : items.Where(i => !ids.Contains(i.Id));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = "%" + filter.Search.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
            items = items.Where(i => EF.Functions.ILike(i.Name, pattern, "\\"));
        }

        return items;
    }

    /// <summary>The media among <paramref name="ids"/> the library still shows, in that order: the content of a folder.</summary>
    public async Task<IReadOnlyList<MediaCard>> CardsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        access.DemandView();
        var cards = await Library.Where(i => ids.Contains(i.Id))
            .Select(i => new MediaCard(i.Id, i.Name, i.Width, i.Height, i.Size, i.Kind, i.State, i.Progress, i.Duration))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. ids.Select(id => cards.FirstOrDefault(c => c.Id == id)).OfType<MediaCard>()];
    }

    public async Task<MediaDetails?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        return await Library.Where(i => i.Id == id)
            .Select(i => new MediaDetails(
                i.Id, i.Name, i.ContentType, i.Width, i.Height, i.Size, i.CreatedAt, i.CreatedBy, i.Version,
                i.Kind, i.State, i.Progress, i.Duration, i.HasSound, i.SourceFormat, i.SourceSize, i.OriginalId))
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Each file is taken or refused on its own (rule 2); the caller checks the number of files.</summary>
    public async Task<IReadOnlyList<ImportedFile>> ImportAsync(IReadOnlyList<UploadedFile> files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        access.DemandEdit();
        var results = new List<ImportedFile>();
        foreach (var file in files)
        {
            results.Add(await ImportOneAsync(file, attached: false, cancellationToken).ConfigureAwait(false));
        }

        if (results.Where(r => r.Id is not null).ToList() is { Count: > 0 } imported)
        {
            await journal.RecordAsync(
                new Activity(ActivityKind.MediaImported, NameOf(imported[0].FileName), Media: imported.Select(r => r.Id!.Value).ToList(), Count: imported.Count),
                CancellationToken.None).ConfigureAwait(false);
        }

        return results;
    }

    public async Task<MediaOutcome> RenameAsync(Guid id, string? name, uint version, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return MediaOutcome.NameMissing;
        }

        if (trimmed.Length > MediaItem.NameMaxLength)
        {
            return MediaOutcome.NameTooLong;
        }

        if (await db.Items.SingleOrDefaultAsync(i => i.Id == id, cancellationToken).ConfigureAwait(false) is not { } item)
        {
            return MediaOutcome.NotFound;
        }

        if (item.Version != version)
        {
            return MediaOutcome.Changed;
        }

        item.Name = trimmed;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return MediaOutcome.Done;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return MediaOutcome.Changed;
        }
    }

    /// <summary>What uses the media, by name (rule 9): an empty list means it can be deleted.</summary>
    public async Task<IReadOnlyList<string>> UsedByAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var names = new List<string>();
        foreach (var usage in usages)
        {
            names.AddRange(await usage.UsedByAsync(id, cancellationToken).ConfigureAwait(false));
        }

        return names.Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<MediaOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await Library.SingleOrDefaultAsync(i => i.Id == id, cancellationToken).ConfigureAwait(false) is not { } item)
        {
            return MediaOutcome.NotFound;
        }

        if ((await UsedByAsync(id, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return MediaOutcome.InUse;
        }

        var replaced = await db.Items.Where(i => i.ReplacedById == id).ToListAsync(cancellationToken).ConfigureAwait(false);
        await ForgetAsync(item, cancellationToken).ConfigureAwait(false);
        queue.Cancel(item.Id);
        foreach (var hidden in replaced)
        {
            await ForgetIfUnusedAsync(hidden, cancellationToken).ConfigureAwait(false);
        }

        await journal.RecordAsync(new Activity(ActivityKind.MediaDeleted, item.Name, item.Id), cancellationToken).ConfigureAwait(false);
        return MediaOutcome.Done;
    }

    /// <summary>What a copy stopped or failed brought to the library goes (rule 26); a media already in use stays.</summary>
    public async Task DropAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        foreach (var item in await Library.Where(i => ids.Contains(i.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            if ((await UsedByAsync(item.Id, cancellationToken).ConfigureAwait(false)).Count == 0)
            {
                queue.Cancel(item.Id);
                await ForgetAsync(item, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<ImportedFile> ImportOneAsync(UploadedFile file, bool attached, CancellationToken cancellationToken)
    {
        if (file.Length > ImportLimits.MaxVideoBytes)
        {
            return new ImportedFile(file.FileName, ImportRefusal.TooHeavy, null, file.Length);
        }

        await using var source = file.OpenRead();
        var head = new byte[VideoFormats.HeadLength];
        var read = await source.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        if (VideoFormats.Recognize(head.AsSpan(0, read)) is { } format)
        {
            return await videos.ImportAsync(file, format, head.AsMemory(0, read), source, attached, cancellationToken).ConfigureAwait(false);
        }

        if (file.Length > MaxBytes)
        {
            return new ImportedFile(file.FileName, ImportRefusal.TooHeavy);
        }

        if (await rules.RefusedAsync(video: false, file.Length, 0, cancellationToken).ConfigureAwait(false) is { } full)
        {
            return new ImportedFile(file.FileName, full, null, file.Length);
        }

        byte[] content;
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await buffer.WriteAsync(head.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            content = buffer.ToArray();
        }

        var (image, refusal) = ImageInspector.Inspect(content);
        if (image is null)
        {
            return new ImportedFile(file.FileName, refusal switch
            {
                ImageRefusal.UnsupportedType => ImportRefusal.UnsupportedType,
                ImageRefusal.TooLarge => ImportRefusal.TooLarge,
                _ => ImportRefusal.Unreadable,
            });
        }

        var stored = image.Upright ?? content;
        var item = new MediaItem
        {
            Id = Guid.CreateVersion7(),
            Name = NameOf(file.FileName),
            Kind = MediaKind.Image,
            ContentType = image.ContentType,
            Extension = image.Extension,
            Width = image.Width,
            Height = image.Height,
            Size = stored.Length,
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = access.AccountId,
            Attached = attached,
        };
        db.Items.Add(item);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var fileKey = StorageKeys.File(item.OrganizationId, item.Id, item.Extension);
        var thumbnailKey = StorageKeys.Thumbnail(item.OrganizationId, item.Id);
        try
        {
            await storage.WriteAsync(fileKey, new MemoryStream(stored), cancellationToken).ConfigureAwait(false);
            await storage.WriteAsync(thumbnailKey, new MemoryStream(image.Thumbnail), cancellationToken).ConfigureAwait(false);
            return new ImportedFile(file.FileName, null, item.Id);
        }
        catch (Exception error) when (error is IOException or OperationCanceledException)
        {
            await DeleteQuietlyAsync(fileKey).ConfigureAwait(false);
            await DeleteQuietlyAsync(thumbnailKey).ConfigureAwait(false);
            db.Items.Remove(item);
            await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            if (error is OperationCanceledException)
            {
                throw;
            }

            LogStorageFailed(logger, error, item.Id);
            return new ImportedFile(file.FileName, ImportRefusal.StorageFailed);
        }
    }

    /// <summary>Removes what an import that failed may have left; a store that still fails leaves it there.</summary>
    private async Task DeleteQuietlyAsync(string key)
    {
        try
        {
            await storage.DeleteAsync(key, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>The file name without its extension (rule 5); « Image » for a file without a usable name.</summary>
    internal static string NameOf(string? fileName)
    {
        var name = Path.GetFileNameWithoutExtension(Path.GetFileName(fileName ?? "")).Trim();
        if (name.Length == 0)
        {
            return "Image";
        }

        return name.Length > MediaItem.NameMaxLength ? name[..MediaItem.NameMaxLength].TrimEnd() : name;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The files of media {MediaId} could not be written.")]
    private static partial void LogStorageFailed(ILogger logger, Exception error, Guid mediaId);
}
