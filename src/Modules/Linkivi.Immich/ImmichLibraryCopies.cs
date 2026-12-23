using Linkivi.Accounts.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Immich;

/// <summary>« Copier dans la médiathèque » from Immich, as the pages follow it (medias.md, rule 26).</summary>
internal sealed class ImmichLibraryCopies(ImmichDbContext db, LibraryCopyRuns runs) : ILibraryCopySource
{
    public LibraryCopyOrigin Origin => LibraryCopyOrigin.Immich;

    public async Task<IReadOnlyList<LibraryCopy>> LastAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken = default)
    {
        // The most recent first, then the first of each item: a file is copied a few times at most.
        var copies = await db.LibraryCopies.AsNoTracking().Where(c => !c.Attached && itemIds.Contains(c.ItemId)).OrderByDescending(c => c.RequestedAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ViewAsync(copies.Where(c => !runs.Cancelled(c.Id)).DistinctBy(c => c.ItemId), cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<LibraryCopy>> FollowedAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        var copies = await db.LibraryCopies.AsNoTracking()
            .Where(c => !c.Attached && (c.State == ImmichCopyState.Waiting || c.State == ImmichCopyState.Running || (c.RequestedBy == accountId && !c.Closed && c.RequestedAt > since)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ViewAsync(copies.Where(c => !runs.Cancelled(c.Id)), cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> CancelAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default)
    {
        var copy = await db.LibraryCopies.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == id && !c.Attached && c.RequestedBy == accountId && (c.State == ImmichCopyState.Waiting || c.State == ImmichCopyState.Running), cancellationToken)
            .ConfigureAwait(false);
        if (copy is null)
        {
            return false;
        }

        if (runs.Cancel(id))
        {
            // Its worker stops, then forgets it.
            return true;
        }

        if (await db.LibraryCopies.Where(c => c.Id == id && (c.State == ImmichCopyState.Waiting || c.State == ImmichCopyState.Running)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) == 0)
        {
            return false;
        }

        return true;
    }

    public Task CloseAsync(Guid? id, Guid accountId, CancellationToken cancellationToken = default) =>
        db.LibraryCopies.Where(c => c.RequestedBy == accountId && !c.Closed && (id == null || c.Id == id) && (c.State == ImmichCopyState.Done || c.State == ImmichCopyState.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Closed, true), cancellationToken);

    /// <summary>A copy asked for again takes the place of the ended ones of the same item in the panel.</summary>
    public static Task ReplaceAsync(ImmichDbContext db, string itemId, CancellationToken cancellationToken) =>
        db.LibraryCopies.Where(c => c.ItemId == itemId && !c.Attached && !c.Closed && (c.State == ImmichCopyState.Done || c.State == ImmichCopyState.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Closed, true), cancellationToken);

    /// <summary>Forgets a copy its worker stopped, in a scope of its own, with what it brought when the person still has the right to.</summary>
    public static async Task ForgetAsync(IServiceProvider services, Guid id, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<ImmichDbContext>();
        var copy = await db.LibraryCopies.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false);
        if (copy is null)
        {
            return;
        }

        var member = await services.GetRequiredService<IActingPerson>().EnterAsync(copy.RequestedBy, copy.OrganizationId, cancellationToken).ConfigureAwait(false);
        if (!member)
        {
            services.GetRequiredService<CurrentOrganization>().Enter(copy.OrganizationId);
        }

        await db.LibraryCopies.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        if (member && services.GetRequiredService<ISignedInPerson>().Organization?.CanEdit == true)
        {
            await services.GetRequiredService<IMediaLibrary>().DropAsync(copy.MediaId is { } media ? [media] : [], cancellationToken).ConfigureAwait(false);
        }
    }

    private Task<IReadOnlyList<LibraryCopy>> ViewAsync(IEnumerable<ImmichLibraryCopy> copies, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<LibraryCopy>>(copies.Select(View).ToList());
    }

    private LibraryCopy View(ImmichLibraryCopy copy) =>
        new(copy.Id, LibraryCopyOrigin.Immich, copy.ItemId, copy.Name, copy.State switch
        {
            ImmichCopyState.Done => LibraryCopyStep.Done,
            ImmichCopyState.Failed => LibraryCopyStep.Failed,
            ImmichCopyState.Running => LibraryCopyStep.Copying,
            _ => LibraryCopyStep.Preparing,
        }, copy.RequestedBy, copy.RequestedAt)
        {
            Video = copy.Video,
            Percent = runs.PercentOf(copy.Id),
            Media = copy.MediaId is { } media ? [media] : [],
            Problem = copy.Problem,
            Size = copy.Size,
            Seconds = copy.Seconds,
            Closed = copy.Closed,
        };
}
