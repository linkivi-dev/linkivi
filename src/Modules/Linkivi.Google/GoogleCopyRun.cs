using System.Text.Json;
using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>
/// One copy, in the scope of the member who asked for it (ADR 0043): each slide becomes a media kept with the content
/// (<see cref="IAttachedMedia"/>), the progress is saved slide by slide, and the module that keeps the contents is told before the copy is marked
/// done, so a page that sees « done » sees the slides too.
/// </summary>
internal sealed class GoogleCopyRun(
    GoogleDbContext db, GoogleSession session, IGoogleFileSource source, IAttachedMedia attached, IImportRules rules, IEnumerable<IGoogleCopyListener> listeners,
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

            if (file.Slides.Count is 0 or > IGoogleFiles.MaxSlides)
            {
                return GoogleCopyProblem.Refused;
            }

            if (await rules.RefusedAsync(false, 0, 0, cancellationToken).ConfigureAwait(false) is not null)
            {
                return GoogleCopyProblem.StorageFull;
            }

            copy.FileUpdatedAt = file.UpdatedAt;
            copy.SlideCount = file.Slides.Count;
            copy.Skipped = file.Slides.Select((s, i) => (s.Skipped, Number: i + 1)).Where(s => s.Skipped).Select(s => s.Number).ToList();
            copy.SlideIds = file.Slides.Select(s => s.Id).ToList();
            copy.Slides = [];
            foreach (var slide in file.Slides)
            {
                var kept = await KeepAsync(file, slide, copy.Slides.Count + 1, access, cancellationToken).ConfigureAwait(false);
                if (kept.Id is not { } media)
                {
                    return kept.Refusal == ImportRefusal.StorageFull ? GoogleCopyProblem.StorageFull : GoogleCopyProblem.Refused;
                }

                copy.Slides = [.. copy.Slides, media];
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return GoogleCopyProblem.None;
        }
        catch (GoogleFileRefusedException)
        {
            return GoogleCopyProblem.Refused;
        }
        catch (Exception e) when (e is HttpRequestException or GoogleAccessException or TaskCanceledException or JsonException
            && !cancellationToken.IsCancellationRequested)
        {
            if (e is GoogleAccessException)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }

            return GoogleCopyProblem.Down;
        }
    }

    private async Task<ImportedFile> KeepAsync(GooglePresentation file, GoogleSlide slide, int number, string access, CancellationToken cancellationToken)
    {
        var max = await rules.MaxBytesAsync(false, cancellationToken).ConfigureAwait(false);
        var content = await source.SlideAsync(access, file.Id, slide.Id, max, cancellationToken).ConfigureAwait(false);
        await using (content.ConfigureAwait(false))
        {
            return await attached.AttachAsync(new UploadedFile($"{file.Name} {number}.png", content.Length, () => content), cancellationToken).ConfigureAwait(false);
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
