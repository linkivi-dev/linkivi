using Linkivi.Canva.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Canva;

/// <summary>
/// One export, in the scope of the member who asked for it (ADR 0036): Canva makes the files, each page becomes a media kept with the content
/// (<see cref="IAttachedMedia"/>), the progress is saved page by page, and the module that keeps the contents is told before the export is marked done, so a page that sees « done » sees the pages too.
/// </summary>
internal sealed class CanvaExportRun(
    CanvaDbContext db, CanvaSession session, ICanvaDesignSource source, IAttachedMedia attached, IMediaLibrary library, IImportRules rules,
    IEnumerable<ICanvaExportListener> listeners, CanvaProgress progress, TimeProvider clock)
{
    /// <summary>How long Canva may take to make the files, and the converter to make a video ready.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(30);

    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    public async Task ExportAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await db.Exports.SingleOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false) is not { } export)
        {
            return;
        }

        export.State = CanvaExportState.Running;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        CanvaExportProblem problem;
        try
        {
            problem = await MakeAsync(export, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            progress.Forget(id);
        }

        if (problem != CanvaExportProblem.None)
        {
            await FailAsync(id, problem, cancellationToken).ConfigureAwait(false);
            return;
        }

        export.State = CanvaExportState.Done;
        export.ExportedAt = clock.GetUtcNow();
        await TellAsync(export, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task FailAsync(Guid id, CanvaExportProblem problem, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        if (await db.Exports.SingleOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false) is not { } export)
        {
            return;
        }

        // Canva makes the files again at the next try: the pages already in the library would be there twice.
        var brought = export.ToLibrary ? export.Pages : [];
        export.State = CanvaExportState.Failed;
        export.Problem = problem;
        export.Pages = export.ToLibrary ? [] : export.Pages;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await DropAsync(brought, cancellationToken).ConfigureAwait(false);
        await TellAsync(export, cancellationToken).ConfigureAwait(false);
    }

    private async Task DropAsync(List<Guid> brought, CancellationToken cancellationToken)
    {
        if (brought.Count == 0)
        {
            return;
        }

        try
        {
            await library.DropAsync(brought, cancellationToken).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
            // The member lost the right meanwhile: the pages stay in the library, where another one deletes them.
        }
    }

    private async Task<CanvaExportProblem> MakeAsync(CanvaExport export, CancellationToken cancellationToken)
    {
        try
        {
            var (reach, access) = await session.AccessAsync(cancellationToken).ConfigureAwait(false);
            if (access is null)
            {
                return reach == CanvaReach.Down ? CanvaExportProblem.Down : CanvaExportProblem.Lost;
            }

            if (await source.FindAsync(access, export.DesignId, cancellationToken).ConfigureAwait(false) is not { } design)
            {
                return CanvaExportProblem.Gone;
            }

            export.DesignUpdatedAt = design.UpdatedAt;
            var job = await FinishedAsync(access, await source.StartExportAsync(access, design, export.IsVideo, cancellationToken).ConfigureAwait(false), cancellationToken)
                .ConfigureAwait(false);
            if (job.State != CanvaJobState.Done || job.Files.Count == 0)
            {
                return job.Refused ? CanvaExportProblem.Refused : CanvaExportProblem.Down;
            }

            if (job.Files.Count > ICanvaDesigns.MaxPages)
            {
                return CanvaExportProblem.Refused;
            }

            if (await rules.RefusedAsync(export.IsVideo, 0, 0, cancellationToken).ConfigureAwait(false) is { } full)
            {
                return Problem(full);
            }

            export.PageCount = job.Files.Count;
            foreach (var file in job.Files.Skip(export.Pages.Count))
            {
                var kept = await KeepAsync(export, file, cancellationToken).ConfigureAwait(false);
                if (kept.Id is not { } media)
                {
                    return Problem(kept.Refusal);
                }

                export.Pages = [.. export.Pages, media];
                // Noted even when the copy is asked to stop meanwhile, so that what it brought goes with it.
                await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            }

            return export.IsVideo ? await ReadyAsync(export, cancellationToken).ConfigureAwait(false) : CanvaExportProblem.None;
        }
        catch (CanvaFileRefusedException refused)
        {
            return refused.TooHeavy && export.IsVideo ? CanvaExportProblem.TooHeavy : CanvaExportProblem.Refused;
        }
        catch (Exception e) when (e is HttpRequestException or CanvaAccessException or TaskCanceledException or System.Text.Json.JsonException
            && !cancellationToken.IsCancellationRequested)
        {
            if (e is CanvaAccessException)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }

            return CanvaExportProblem.Down;
        }
    }

    private static CanvaExportProblem Problem(ImportRefusal? refusal) => refusal switch
    {
        ImportRefusal.TooHeavyForOffer => CanvaExportProblem.TooHeavy,
        ImportRefusal.TooLongForOffer => CanvaExportProblem.TooLong,
        ImportRefusal.StorageFull => CanvaExportProblem.StorageFull,
        _ => CanvaExportProblem.Refused,
    };

    private async Task<CanvaJob> FinishedAsync(string access, string jobId, CancellationToken cancellationToken)
    {
        var until = clock.GetUtcNow() + Patience;
        while (true)
        {
            var job = await source.JobAsync(access, jobId, cancellationToken).ConfigureAwait(false);
            if (job.State != CanvaJobState.Running || clock.GetUtcNow() > until)
            {
                return job;
            }

            await Task.Delay(Pause, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A file of the export as a media kept with the content, or imported into the library for « Copier dans la médiathèque » (medias.md,
    /// rule 22), or why the media library refuses it.
    /// </summary>
    private async Task<ImportedFile> KeepAsync(CanvaExport export, string file, CancellationToken cancellationToken)
    {
        var content = await source.DownloadAsync(
            file, await rules.MaxBytesAsync(export.IsVideo, cancellationToken).ConfigureAwait(false), new Reported(share => progress.Downloaded(export.Id, share)), cancellationToken)
            .ConfigureAwait(false);
        await using (content.ConfigureAwait(false))
        {
            var name = export.IsVideo ? $"{export.Title}.mp4" : export.ToLibrary && export.PageCount == 1 ? $"{export.Title}.png" : $"{export.Title} {export.Pages.Count + 1}.png";
            var upload = new UploadedFile(name, content.Length, () => content);
            return export.ToLibrary
                ? (await library.ImportAsync([upload], cancellationToken).ConfigureAwait(false))[0]
                : await attached.AttachAsync(upload, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The video of a video design, once converted, and its length.</summary>
    private async Task<CanvaExportProblem> ReadyAsync(CanvaExport export, CancellationToken cancellationToken)
    {
        var until = clock.GetUtcNow() + Patience;
        while (clock.GetUtcNow() <= until)
        {
            var found = await library.FindAsync(export.Pages, cancellationToken).ConfigureAwait(false);
            if (found.Count == 0 || found.Values.Any(m => m.Failed))
            {
                return CanvaExportProblem.Refused;
            }

            if (found.Values.All(m => m.Ready))
            {
                export.VideoSeconds = (int)Math.Ceiling(found.Values.Max(m => m.Duration ?? 1));
                return export.VideoSeconds > ICanvaDesigns.MaxVideoSeconds ? CanvaExportProblem.Refused : CanvaExportProblem.None;
            }

            await Task.Delay(Pause / 2, cancellationToken).ConfigureAwait(false);
        }

        return CanvaExportProblem.Down;
    }

    private async Task TellAsync(CanvaExport export, CancellationToken cancellationToken)
    {
        foreach (var listener in listeners)
        {
            await listener.ExportedAsync(export.View(), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Reports at once, on the downloading thread (Progress&lt;T&gt; would post them later).</summary>
    private sealed class Reported(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
