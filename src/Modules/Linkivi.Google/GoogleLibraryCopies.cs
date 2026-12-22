using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Modularity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Google;

/// <summary>« Copier dans la médiathèque » from Google, as the pages follow it (medias.md, rule 26).</summary>
internal sealed class GoogleLibraryCopies(GoogleDbContext db, LibraryCopyRuns runs, IMediaLibrary library) : ILibraryCopySource
{
    public LibraryCopyOrigin Origin => LibraryCopyOrigin.Google;

    public async Task<IReadOnlyList<LibraryCopy>> LastAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken = default)
    {
        // The most recent first, then the first of each item: a file is copied a few times at most.
        var copies = await db.Copies.AsNoTracking().Where(c => c.ToLibrary && itemIds.Contains(c.FileId)).OrderByDescending(c => c.RequestedAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ViewAsync(copies.Where(c => !runs.Cancelled(c.Id)).DistinctBy(c => c.FileId), cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<LibraryCopy>> FollowedAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        var copies = await db.Copies.AsNoTracking()
            .Where(c => c.ToLibrary && (c.State == GoogleCopyState.Waiting || c.State == GoogleCopyState.Running || (c.RequestedBy == accountId && !c.Closed && c.RequestedAt > since)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ViewAsync(copies.Where(c => !runs.Cancelled(c.Id)), cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> CancelAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default)
    {
        var copy = await db.Copies.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == id && c.ToLibrary && c.RequestedBy == accountId && (c.State == GoogleCopyState.Waiting || c.State == GoogleCopyState.Running), cancellationToken)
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

        if (await db.Copies.Where(c => c.Id == id && (c.State == GoogleCopyState.Waiting || c.State == GoogleCopyState.Running)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) == 0)
        {
            return false;
        }

        await library.DropAsync(copy.Slides, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public Task CloseAsync(Guid? id, Guid accountId, CancellationToken cancellationToken = default) =>
        db.Copies.Where(c => c.ToLibrary && c.RequestedBy == accountId && !c.Closed && (id == null || c.Id == id) && (c.State == GoogleCopyState.Done || c.State == GoogleCopyState.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Closed, true), cancellationToken);

    /// <summary>A copy asked for again takes the place of the ended ones of the same item in the panel.</summary>
    public static Task ReplaceAsync(GoogleDbContext db, string itemId, CancellationToken cancellationToken) =>
        db.Copies.Where(c => c.ToLibrary && c.FileId == itemId && !c.Closed && (c.State == GoogleCopyState.Done || c.State == GoogleCopyState.Failed))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Closed, true), cancellationToken);

    /// <summary>Forgets a copy its worker stopped, in a scope of its own, with what it brought when the person still has the right to.</summary>
    public static async Task ForgetAsync(IServiceProvider services, Guid id, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<GoogleDbContext>();
        var copy = await db.Copies.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false);
        if (copy is null)
        {
            return;
        }

        var member = await services.GetRequiredService<IActingPerson>().EnterAsync(copy.RequestedBy, copy.OrganizationId, cancellationToken).ConfigureAwait(false);
        if (!member)
        {
            services.GetRequiredService<CurrentOrganization>().Enter(copy.OrganizationId);
        }

        await db.Copies.Where(c => c.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        if (member && services.GetRequiredService<ISignedInPerson>().Organization?.CanEdit == true)
        {
            await services.GetRequiredService<IMediaLibrary>().DropAsync(copy.Slides, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<IReadOnlyList<LibraryCopy>> ViewAsync(IEnumerable<GoogleCopy> found, CancellationToken cancellationToken)
    {
        var copies = found.ToList();
        var ids = copies.Select(c => c.FileId).Distinct().ToList();
        var files = ids.Count == 0 ? [] : await db.Files.AsNoTracking().Where(f => ids.Contains(f.FileId)).ToDictionaryAsync(f => f.FileId, cancellationToken).ConfigureAwait(false);
        return copies.Where(c => files.ContainsKey(c.FileId)).Select(c => View(c, files[c.FileId])).ToList();
    }

    private LibraryCopy View(GoogleCopy copy, ChosenFile file)
    {
        var whole = file.Form is DriveForm.Image or DriveForm.Video;
        var step = copy.State switch
        {
            GoogleCopyState.Done => LibraryCopyStep.Done,
            GoogleCopyState.Failed => LibraryCopyStep.Failed,
            GoogleCopyState.Running when whole || copy.SlideCount > 0 => LibraryCopyStep.Copying,
            _ => LibraryCopyStep.Preparing,
        };
        return new LibraryCopy(copy.Id, LibraryCopyOrigin.Google, copy.FileId, file.Form is null ? file.Name : Path.GetFileNameWithoutExtension(file.Name), step, copy.RequestedBy, copy.RequestedAt)
        {
            Video = file.Form == DriveForm.Video,
            Percent = runs.PercentOf(copy.Id),
            Pages = whole ? 0 : copy.SlideCount,
            Media = copy.Slides,
            Problem = copy.Problem switch
            {
                GoogleCopyProblem.None => LibraryCopyProblem.None,
                GoogleCopyProblem.Down => LibraryCopyProblem.Down,
                GoogleCopyProblem.Lost => LibraryCopyProblem.Lost,
                GoogleCopyProblem.Gone => LibraryCopyProblem.Gone,
                GoogleCopyProblem.TooHeavy => LibraryCopyProblem.TooHeavy,
                GoogleCopyProblem.TooLong => LibraryCopyProblem.TooLong,
                GoogleCopyProblem.StorageFull => LibraryCopyProblem.StorageFull,
                _ => LibraryCopyProblem.Refused,
            },
            Closed = copy.Closed,
        };
    }
}
