using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Canva;

/// <summary>« Copier dans la médiathèque » from Canva, as the pages follow it (medias.md, rule 26).</summary>
internal sealed class CanvaLibraryCopies(CanvaDbContext db, LibraryCopyRuns runs, CanvaProgress progress, IMediaLibrary library) : ILibraryCopySource
{
    public LibraryCopyOrigin Origin => LibraryCopyOrigin.Canva;

    public async Task<IReadOnlyList<LibraryCopy>> LastAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken = default)
    {
        // The most recent first, then the first of each item: a file is copied a few times at most.
        var copies = await db.Exports.AsNoTracking().Where(c => c.ToLibrary && itemIds.Contains(c.DesignId)).OrderByDescending(c => c.RequestedAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ViewAsync(copies.Where(c => !runs.Cancelled(c.Id)).DistinctBy(c => c.DesignId), cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<LibraryCopy>> FollowedAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        var copies = await db.Exports.AsNoTracking()
            .Where(c => c.ToLibrary && (c.State == CanvaExportState.Waiting || c.State == CanvaExportState.Running || (c.RequestedBy == accountId && !c.Closed && c.RequestedAt > since)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ViewAsync(copies.Where(c => !runs.Cancelled(c.Id)), cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> CancelAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default)
    {
        var copy = await db.Exports.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == id && c.ToLibrary && c.RequestedBy == accountId && (c.State == CanvaExportState.Waiting || c.State == CanvaExportState.Running), cancellationToken)
            .ConfigureAwait(false);
        if (copy is null || (copy.IsVideo && copy.Pages.Count > 0))
        {
            return false;
        }

        if (runs.Cancel(id))
        {
            // Its worker stops, then forgets it.
            return true;
        }

        if (await db.Exports.Where(c => c.Id == id && (c.State == CanvaExportState.Waiting || c.State == CanvaExportState.Running)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) == 0)
        {
            return false;
        }

        await library.DropAsync(copy.Pages, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public Task CloseAsync(Guid? id, Guid accountId, CancellationToken cancellationToken = default) =>
        db.Exports.Where(c => c.ToLibrary && c.RequestedBy == accountId && !c.Closed && (id == null || c.Id == id) && (c.State == CanvaExportState.Done || c.State == CanvaExportState.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Closed, true), cancellationToken);

    /// <summary>A copy asked for again takes the place of the ended ones of the same item in the panel.</summary>
    public static Task ReplaceAsync(CanvaDbContext db, string itemId, CancellationToken cancellationToken) =>
        db.Exports.Where(c => c.ToLibrary && c.DesignId == itemId && !c.Closed && (c.State == CanvaExportState.Done || c.State == CanvaExportState.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Closed, true), cancellationToken);

    /// <summary>Forgets a copy its worker stopped, in a scope of its own, with what it brought when the person still has the right to.</summary>
    public static async Task ForgetAsync(IServiceProvider services, Guid id, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<CanvaDbContext>();
        var copy = await db.Exports.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false);
        if (copy is null)
        {
            return;
        }

        var member = await services.GetRequiredService<IActingPerson>().EnterAsync(copy.RequestedBy, copy.OrganizationId, cancellationToken).ConfigureAwait(false);
        if (!member)
        {
            services.GetRequiredService<CurrentOrganization>().Enter(copy.OrganizationId);
        }

        await db.Exports.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        if (member && services.GetRequiredService<ISignedInPerson>().Organization?.CanEdit == true)
        {
            await services.GetRequiredService<IMediaLibrary>().DropAsync(copy.Pages, cancellationToken).ConfigureAwait(false);
        }
    }

    private Task<IReadOnlyList<LibraryCopy>> ViewAsync(IEnumerable<CanvaExport> exports, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<LibraryCopy>>(exports.Select(View).ToList());
    }

    private LibraryCopy View(CanvaExport export)
    {
        var downloaded = progress.DownloadedOf(export.Id);
        var step = export.State switch
        {
            CanvaExportState.Done => LibraryCopyStep.Done,
            CanvaExportState.Failed => LibraryCopyStep.Failed,
            CanvaExportState.Running when downloaded is not null || export.Pages.Count > 0 => LibraryCopyStep.Copying,
            _ => LibraryCopyStep.Preparing,
        };
        return new LibraryCopy(export.Id, LibraryCopyOrigin.Canva, export.DesignId, export.Title, step, export.RequestedBy, export.RequestedAt)
        {
            Video = export.IsVideo,
            Percent = downloaded,
            Pages = export.IsVideo ? 0 : export.PageCount,
            Media = export.Pages,
            Problem = export.Problem switch
            {
                CanvaExportProblem.None => LibraryCopyProblem.None,
                CanvaExportProblem.Down => LibraryCopyProblem.Down,
                CanvaExportProblem.Lost => LibraryCopyProblem.Lost,
                CanvaExportProblem.Gone => LibraryCopyProblem.Gone,
                CanvaExportProblem.TooHeavy => LibraryCopyProblem.TooHeavy,
                CanvaExportProblem.TooLong => LibraryCopyProblem.TooLong,
                CanvaExportProblem.StorageFull => LibraryCopyProblem.StorageFull,
                _ => LibraryCopyProblem.Refused,
            },
            Closed = export.Closed,
        };
    }
}
