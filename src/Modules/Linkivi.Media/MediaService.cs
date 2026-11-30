using Linkivi.Media.Contracts;
using Linkivi.Media.Images;
using Linkivi.Media.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Linkivi.Media;

public enum ImportRefusal
{
    UnsupportedType,
    TooHeavy,
    Unreadable,
    TooLarge,
    StorageFailed,
}

public sealed record ImportedFile(string FileName, ImportRefusal? Refusal);

internal enum MediaOutcome
{
    Done,
    NotFound,
    Changed,
    NameMissing,
    NameTooLong,
    InUse,
}

public sealed record MediaCard(Guid Id, string Name, int Width, int Height, long Size);

public sealed record MediaDetails(Guid Id, string Name, string ContentType, int Width, int Height, long Size, DateTimeOffset CreatedAt, Guid CreatedBy, uint Version);

internal sealed record MediaListing(IReadOnlyList<MediaCard> Cards, int Total, bool More);

/// <summary>The media library of the current organization (spec medias.md, rules 1 to 10).</summary>
internal sealed partial class MediaService(
    MediaDbContext db, MediaAccess access, IMediaStorage storage, IEnumerable<IMediaUsage> usages, TimeProvider clock, ILogger<MediaService> logger)
{
    public const int MaxFiles = 20;
    public const long MaxBytes = 25L * 1024 * 1024;
    public const int PageSize = 60;

    /// <summary>Twenty files of 25 MB and the rest of the form: what one import may send.</summary>
    public const long MaxRequestBytes = (MaxFiles * MaxBytes) + (1024 * 1024);

    /// <summary>The most recent first, filtered by name; « Afficher plus » shows <paramref name="count"/> of them.</summary>
    public async Task<MediaListing> ListAsync(string? search, int count = PageSize, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        IQueryable<MediaItem> items = db.Items;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
            items = items.Where(i => EF.Functions.ILike(i.Name, pattern, "\\"));
        }

        var total = await items.CountAsync(cancellationToken).ConfigureAwait(false);
        var cards = await items.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
            .Take(Math.Max(PageSize, count))
            .Select(i => new MediaCard(i.Id, i.Name, i.Width, i.Height, i.Size))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new MediaListing(cards, total, total > cards.Count);
    }

    public async Task<MediaDetails?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        return await db.Items.Where(i => i.Id == id)
            .Select(i => new MediaDetails(i.Id, i.Name, i.ContentType, i.Width, i.Height, i.Size, i.CreatedAt, i.CreatedBy, i.Version))
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Each file is taken or refused on its own (rule 2); the caller checks the number of files.</summary>
    public async Task<IReadOnlyList<ImportedFile>> ImportAsync(IReadOnlyList<IFormFile> files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        access.DemandEdit();
        var results = new List<ImportedFile>();
        foreach (var file in files)
        {
            results.Add(new ImportedFile(file.FileName, await ImportOneAsync(file, cancellationToken).ConfigureAwait(false)));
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
        if (await db.Items.SingleOrDefaultAsync(i => i.Id == id, cancellationToken).ConfigureAwait(false) is not { } item)
        {
            return MediaOutcome.NotFound;
        }

        if ((await UsedByAsync(id, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return MediaOutcome.InUse;
        }

        db.Items.Remove(item);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        storage.Delete(StorageKeys.File(item.OrganizationId, item.Id, item.Extension));
        storage.Delete(StorageKeys.Thumbnail(item.OrganizationId, item.Id));
        return MediaOutcome.Done;
    }

    private async Task<ImportRefusal?> ImportOneAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length > MaxBytes)
        {
            return ImportRefusal.TooHeavy;
        }

        byte[] content;
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await file.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            content = buffer.ToArray();
        }

        var (image, refusal) = ImageInspector.Inspect(content);
        if (image is null)
        {
            return refusal switch
            {
                ImageRefusal.UnsupportedType => ImportRefusal.UnsupportedType,
                ImageRefusal.TooLarge => ImportRefusal.TooLarge,
                _ => ImportRefusal.Unreadable,
            };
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
        };
        db.Items.Add(item);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var fileKey = StorageKeys.File(item.OrganizationId, item.Id, item.Extension);
        var thumbnailKey = StorageKeys.Thumbnail(item.OrganizationId, item.Id);
        try
        {
            await storage.WriteAsync(fileKey, new MemoryStream(stored), cancellationToken).ConfigureAwait(false);
            await storage.WriteAsync(thumbnailKey, new MemoryStream(image.Thumbnail), cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception error) when (error is IOException or OperationCanceledException)
        {
            storage.Delete(fileKey);
            storage.Delete(thumbnailKey);
            db.Items.Remove(item);
            await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            if (error is OperationCanceledException)
            {
                throw;
            }

            LogStorageFailed(logger, error, item.Id);
            return ImportRefusal.StorageFailed;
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
