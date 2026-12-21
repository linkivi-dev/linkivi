using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;

namespace Linkivi.Immich;

/// <summary>
/// « Copier dans la médiathèque » (medias.md, rule 24): the file is kept on the disk while it arrives, cut beyond the size of a media (25 MB a
/// photo, 2 GB a video), then imported as if the person had sent it.
/// </summary>
internal static class ImmichCopier
{
    public static async Task<ImmichCopy> ImportAsync(IMediaLibrary library, ImmichItem item, ImmichFile file, bool video, CancellationToken cancellationToken)
    {
        var max = video ? ImportLimits.MaxVideoBytes : ImportLimits.MaxBytes;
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
                        return new ImmichCopy(ImmichReach.Ready, null, Refused: true);
                    }

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
            }

            var upload = new UploadedFile(Name(item, file.ContentType, video), length, () => File.OpenRead(path));
            var kept = (await library.ImportAsync([upload], cancellationToken).ConfigureAwait(false))[0];
            return new ImmichCopy(ImmichReach.Ready, kept.Id, Refused: kept.Id is null);
        }
        catch (Exception error) when (ImmichHttp.Failed(error) && !cancellationToken.IsCancellationRequested)
        {
            return new ImmichCopy(ImmichReach.Down, null);
        }
        finally
        {
            File.Delete(path);
        }
    }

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
