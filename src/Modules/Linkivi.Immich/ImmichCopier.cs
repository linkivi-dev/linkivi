using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;

namespace Linkivi.Immich;

/// <summary>
/// « Copier dans la médiathèque » (medias.md, rule 24): the file is kept on the disk while it arrives, cut beyond the size of a media (25 MB a
/// photo, the limit of the offer for a video), then imported as if the person had sent it.
/// </summary>
internal static class ImmichCopier
{
    public static async Task<ImmichCopy> ImportAsync(
        IMediaLibrary library, IImportRules rules, ImmichItem item, ImmichFile file, bool video, CancellationToken cancellationToken)
    {
        try
        {
            var kept = await KeepAsync(rules, async upload => (await library.ImportAsync([upload], cancellationToken).ConfigureAwait(false))[0], item, file, video, cancellationToken)
                .ConfigureAwait(false);
            return new ImmichCopy(ImmichReach.Ready, kept.Id, Refused: kept.Id is null) { OverOffer = IsOfOffer(kept) ? kept : null };
        }
        catch (Exception error) when (ImmichHttp.Failed(error) && !cancellationToken.IsCancellationRequested)
        {
            return new ImmichCopy(ImmichReach.Down, null);
        }
    }

    /// <summary>The file written on the disk while it arrives, then given to <paramref name="keep"/>; what the offer refuses is not read whole. Network errors pass.</summary>
    public static async Task<ImportedFile> KeepAsync(
        IImportRules rules, Func<UploadedFile, Task<ImportedFile>> keep, ImmichItem item, ImmichFile file, bool video, CancellationToken cancellationToken)
    {
        var name = Name(item, file.ContentType, video);
        var seconds = item.Duration.TotalSeconds;
        if (await rules.RefusedAsync(video, file.Length ?? 0, seconds, cancellationToken).ConfigureAwait(false) is { } early)
        {
            return new ImportedFile(name, early, null, file.Length ?? 0, seconds);
        }

        var max = await rules.MaxBytesAsync(video, cancellationToken).ConfigureAwait(false);
        var path = Path.GetTempFileName();
        try
        {
            long length = 0;
            await using (var target = File.Create(path))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await file.Content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    length += read;
                    if (length > max)
                    {
                        return new ImportedFile(name, video && max < ImportLimits.MaxVideoBytes ? ImportRefusal.TooHeavyForOffer : ImportRefusal.TooHeavy);
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
            }

            return await keep(new UploadedFile(name, length, () => File.OpenRead(path))).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(path);
        }
    }

    public static bool IsOfOffer(ImportedFile file) => file.Refusal is ImportRefusal.TooHeavyForOffer or ImportRefusal.TooLongForOffer or ImportRefusal.StorageFull;

    /// <summary>The name of the file in Immich; for a photo, the extension of the picture Immich gave (« IMG_1003.HEIC » becomes « IMG_1003.jpg »).</summary>
    public static string Name(ImmichItem item, string contentType, bool video)
    {
        var name = string.IsNullOrWhiteSpace(item.FileName) ? (video ? "Immich.mp4" : "Immich.jpg") : Path.GetFileName(item.FileName);
        if (video)
        {
            return name;
        }

        var extension = contentType.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            "image/gif" => ".gif",
            _ => ".jpg",
        };
        return Path.GetFileNameWithoutExtension(name) + extension;
    }
}
