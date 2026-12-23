using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Immich;

/// <summary>One copy of a photo or a video, in the scope of the member who asked: imported as if the person had sent it, or kept with the contents.</summary>
internal sealed class ImmichLibraryCopyRun(
    ImmichDbContext db, IImmichServer server, ImmichKey access, IMediaLibrary library, IAttachedMedia attached, IImportRules rules, LibraryCopyRuns runs)
{
    public async Task CopyAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await db.LibraryCopies.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is not { } copy)
        {
            return;
        }

        copy.State = ImmichCopyState.Running;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        copy.Problem = await MakeAsync(copy, cancellationToken).ConfigureAwait(false);
        copy.State = copy.Problem == LibraryCopyProblem.None ? ImmichCopyState.Done : ImmichCopyState.Failed;

        // Noted even when the copy is asked to stop meanwhile, so that what it brought goes with it.
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public Task FailAsync(Guid id, CancellationToken cancellationToken) =>
        db.LibraryCopies.Where(c => c.Id == id).ExecuteUpdateAsync(
            s => s.SetProperty(c => c.State, ImmichCopyState.Failed).SetProperty(c => c.Problem, LibraryCopyProblem.Refused), cancellationToken);

    private async Task<LibraryCopyProblem> MakeAsync(ImmichLibraryCopy copy, CancellationToken cancellationToken)
    {
        if (await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            return LibraryCopyProblem.Lost;
        }

        var item = await server.ItemAsync(address, key, Guid.Parse(copy.ItemId), cancellationToken).ConfigureAwait(false);
        if (item.Value is not { } found)
        {
            return await HeardAsync(item.Hearing, cancellationToken).ConfigureAwait(false);
        }

        var file = await server.FileAsync(address, key, Guid.Parse(copy.ItemId), copy.Video ? ImmichWanted.Original : ImmichWanted.Full, null, cancellationToken)
            .ConfigureAwait(false);
        if (file.Value is not { } content)
        {
            return await HeardAsync(file.Hearing, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await using (content.ConfigureAwait(false))
            {
                var kept = await ImmichCopier.KeepAsync(
                    rules, upload => ImportAsync(copy, upload, cancellationToken), found, content, copy.Video, cancellationToken,
                    runs.ProgressOf(copy.Id)).ConfigureAwait(false);
                (copy.MediaId, copy.Size, copy.Seconds) = (kept.Id, kept.Size, kept.Seconds);
                return kept.Id is not null ? LibraryCopyProblem.None : kept.Refusal switch
                {
                    ImportRefusal.TooHeavyForOffer => LibraryCopyProblem.TooHeavy,
                    ImportRefusal.TooLongForOffer => LibraryCopyProblem.TooLong,
                    ImportRefusal.StorageFull => LibraryCopyProblem.StorageFull,
                    _ => LibraryCopyProblem.Refused,
                };
            }
        }
        catch (Exception error) when (ImmichHttp.Failed(error) && !cancellationToken.IsCancellationRequested)
        {
            return LibraryCopyProblem.Down;
        }
    }

    private async Task<ImportedFile> ImportAsync(ImmichLibraryCopy copy, UploadedFile upload, CancellationToken cancellationToken) => copy.Attached
        ? await attached.AttachAsync(upload, cancellationToken).ConfigureAwait(false)
        : (await library.ImportAsync([upload], cancellationToken).ConfigureAwait(false))[0];

    private async Task<LibraryCopyProblem> HeardAsync(Hearing hearing, CancellationToken cancellationToken)
    {
        await access.HeardAsync(hearing, cancellationToken).ConfigureAwait(false);
        return hearing switch
        {
            Hearing.Missing => LibraryCopyProblem.Gone,
            Hearing.Refused => LibraryCopyProblem.Lost,
            _ => LibraryCopyProblem.Down,
        };
    }
}
