using System.Text.Json;
using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>
/// One copy, in the scope of the member who asked for it (ADR 0043): each slide, each page of a document, or a file of Google Drive, becomes a media kept with the content
/// (<see cref="IAttachedMedia"/>), the progress is saved slide by slide, and the module that keeps the contents is told before the copy is marked
/// done, so a page that sees « done » sees the slides too.
/// </summary>
internal sealed partial class GoogleCopyRun(
    GoogleDbContext db, GoogleSession session, IGoogleFileSource source, IAttachedMedia attached, IImportRules rules, IMediaLibrary library, IEnumerable<IGoogleCopyListener> listeners,
    TimeProvider clock)
{
    public async Task CopyAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await db.Copies.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is not { } copy)
        {
            return;
        }

        copy.State = GoogleCopyState.Running;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var problem = await MakeAsync(copy, cancellationToken).ConfigureAwait(false);
        if (problem != GoogleCopyProblem.None)
        {
            await FailAsync(id, problem, cancellationToken).ConfigureAwait(false);
            return;
        }

        copy.State = GoogleCopyState.Done;
        copy.CopiedAt = clock.GetUtcNow();
        await TellAsync(copy, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task FailAsync(Guid id, GoogleCopyProblem problem, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        if (await db.Copies.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is not { } copy)
        {
            return;
        }

        var partial = copy.Slides.Count > 0;
        (copy.State, copy.Problem, copy.Slides) = (GoogleCopyState.Failed, problem, []);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (partial)
        {
            await TidyAsync(cancellationToken).ConfigureAwait(false);
        }

        await TellAsync(copy, cancellationToken).ConfigureAwait(false);
    }

    private async Task<GoogleCopyProblem> MakeAsync(GoogleCopy copy, CancellationToken cancellationToken)
    {
        try
        {
            var (reach, access) = await session.AccessAsync(cancellationToken).ConfigureAwait(false);
            if (access is null)
            {
                return reach == GoogleReach.Down ? GoogleCopyProblem.Down : GoogleCopyProblem.Lost;
            }

            if (await source.FindAsync(access, copy.FileId, cancellationToken).ConfigureAwait(false) is not { } file)
            {
                return GoogleCopyProblem.Gone;
            }

            if (file.Form is DriveForm.Image or DriveForm.Video)
            {
                return await KeepMediaAsync(copy, file, access, cancellationToken).ConfigureAwait(false);
            }

            var pdf = file.Form == DriveForm.Pdf ? await ReadPdfAsync(file, access, cancellationToken).ConfigureAwait(false)
                : copy.Kind == GoogleFileKind.Docs ? await source.PdfAsync(access, copy.FileId, cancellationToken).ConfigureAwait(false) : null;
            if (copy.Kind == GoogleFileKind.Docs && pdf is null)
            {
                return GoogleCopyProblem.Gone;
            }

            var count = pdf is null ? file.Slides.Count : PdfPages.Count(pdf);
            if (count is 0 or > IGoogleFiles.MaxSlides)
            {
                return GoogleCopyProblem.Refused;
            }

            if (await rules.RefusedAsync(false, 0, 0, cancellationToken).ConfigureAwait(false) is not null)
            {
                return GoogleCopyProblem.StorageFull;
            }

            copy.FileUpdatedAt = file.UpdatedAt;
            copy.SlideCount = count;
            copy.Skipped = file.Slides.Select((s, i) => (s.Skipped, Number: i + 1)).Where(s => s.Skipped).Select(s => s.Number).ToList();
            copy.SlideIds = file.Slides.Select(s => s.Id).ToList();
            copy.Slides = [];
            if (pdf is not null)
            {
                // The page tells how many pages the document has as soon as they are counted.
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            var shapes = new List<PageShape>();
            for (var number = 1; number <= count; number++)
            {
                Stream image;
                if (pdf is null)
                {
                    var max = await rules.MaxBytesAsync(false, cancellationToken).ConfigureAwait(false);
                    image = await source.SlideAsync(access, file.Id, file.Slides[number - 1].Id, max, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    (image, var shape) = PdfPages.Draw(pdf, number);
                    shapes.Add(shape);
                    copy.Shapes = JsonSerializer.Serialize(shapes);
                }

                var kept = await KeepAsync(image, $"{file.Name} {number}.png", cancellationToken).ConfigureAwait(false);
                if (kept.Id is not { } media)
                {
                    return Problem(kept.Refusal);
                }

                copy.Slides = [.. copy.Slides, media];
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return GoogleCopyProblem.None;
        }
        catch (GoogleFileTooHeavyException) when (copy.Kind == GoogleFileKind.Drive)
        {
            return GoogleCopyProblem.TooHeavy;
        }
        catch (GoogleFileRefusedException)
        {
            return GoogleCopyProblem.Refused;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or GoogleAccessException or TaskCanceledException or JsonException
            && !cancellationToken.IsCancellationRequested)
        {
            if (e is GoogleAccessException)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }

            return GoogleCopyProblem.Down;
        }
    }

    private async Task<ImportedFile> KeepAsync(Stream content, string name, CancellationToken cancellationToken)
    {
        await using (content.ConfigureAwait(false))
        {
            return await attached.AttachAsync(new UploadedFile(name, content.Length, () => content), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The slides of copies that failed go, so that failing again and again never fills the storage; the member may have lost the right.</summary>
    private async Task TidyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await attached.ForgetUnusedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private async Task TellAsync(GoogleCopy copy, CancellationToken cancellationToken)
    {
        foreach (var listener in listeners)
        {
            await listener.CopiedAsync(copy.View(), cancellationToken).ConfigureAwait(false);
        }
    }
}
