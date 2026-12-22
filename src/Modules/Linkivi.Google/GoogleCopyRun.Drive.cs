using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;

namespace Linkivi.Google;

/// <summary>The files of Google Drive (applications.md, rule 130): an image or a video is one media, a PDF the images of its pages.</summary>
internal sealed partial class GoogleCopyRun
{
    /// <summary>A PDF is read whole in memory to draw its pages: a heavier one is refused.</summary>
    public const long MaxPdfBytes = 50 * 1024 * 1024;

    private async Task<byte[]> ReadPdfAsync(GoogleFound file, string access, CancellationToken cancellationToken)
    {
        if (file.Size > MaxPdfBytes)
        {
            throw new GoogleFileTooHeavyException("The PDF is too heavy.");
        }

        var content = await source.ContentAsync(access, file.Id, MaxPdfBytes, null, cancellationToken).ConfigureAwait(false);
        await using (content.ConfigureAwait(false))
        {
            using var kept = new MemoryStream();
            await content.CopyToAsync(kept, cancellationToken).ConfigureAwait(false);
            return kept.ToArray();
        }
    }

    /// <summary>What the offer refuses is told before the file is downloaded, as far as Google says its weight and its length.</summary>
    private async Task<GoogleCopyProblem> KeepMediaAsync(GoogleCopy copy, GoogleFound file, string access, CancellationToken cancellationToken)
    {
        var video = file.Form == DriveForm.Video;
        if (await rules.RefusedAsync(video, file.Size, file.Seconds, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return Problem(refused);
        }

        if ((await AlreadyAsync(copy, file, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return GoogleCopyProblem.None;
        }

        copy.FileUpdatedAt = file.UpdatedAt;
        copy.SlideCount = 1;
        copy.Slides = [];
        var max = await rules.MaxBytesAsync(video, cancellationToken).ConfigureAwait(false);
        var content = await source.ContentAsync(access, file.Id, max, runs.ProgressOf(copy.Id), cancellationToken).ConfigureAwait(false);
        var kept = await KeepAsync(copy, content, NameOf(file) + file.Extension, cancellationToken).ConfigureAwait(false);
        if (kept.Id is not { } media)
        {
            return Problem(kept.Refusal);
        }

        // Noted even when the copy is asked to stop meanwhile, so that what it brought goes with it.
        copy.Slides = [media];
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        if (video)
        {
            var known = (await library.FindAsync([media], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(media);
            copy.Seconds = (int)Math.Ceiling(known?.Duration ?? file.Seconds);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return GoogleCopyProblem.None;
    }

    private static GoogleCopyProblem Problem(ImportRefusal? refusal) => refusal switch
    {
        ImportRefusal.StorageFull => GoogleCopyProblem.StorageFull,
        ImportRefusal.TooHeavyForOffer or ImportRefusal.TooHeavy or ImportRefusal.TooLarge => GoogleCopyProblem.TooHeavy,
        ImportRefusal.TooLongForOffer or ImportRefusal.TooLong => GoogleCopyProblem.TooLong,
        _ => GoogleCopyProblem.Refused,
    };
}
