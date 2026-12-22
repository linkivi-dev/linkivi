using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Immich;

/// <summary>
/// One copy of an album (applications.md, rule 112), in the scope of the member who asked: the most recent items of the album, the photos as
/// Immich's large picture, the videos as sent to Immich (converted like an import), kept with the content; the items a content already has
/// are kept. The contents waiting for it are told at the end.
/// </summary>
internal sealed class ImmichCopyRun(ImmichDbContext db, IImmichServer server, ImmichKey access, IAttachedMedia attached, IImportRules rules, IServiceProvider services, TimeProvider clock)
{
    public async Task CopyAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await db.Copies.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is not { } copy)
        {
            return;
        }

        if (await access.ReadAsync(cancellationToken).ConfigureAwait(false) is not (var address, var key, ImmichReach.Ready))
        {
            await FailAsync(copy, await access.ReachAsync(cancellationToken).ConfigureAwait(false) == ImmichReach.Lost ? ImmichCopyProblem.Lost : ImmichCopyProblem.Refused, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        var listed = await server.ItemsAsync(address, key, Guid.Parse(copy.AlbumId), null, copy.Count, cancellationToken).ConfigureAwait(false);
        if (listed.Value is not { } items)
        {
            await access.HeardAsync(listed.Hearing, cancellationToken).ConfigureAwait(false);
            await FailAsync(copy, Problem(listed.Hearing), cancellationToken).ConfigureAwait(false);
            return;
        }

        copy.State = ImmichCopyState.Running;
        copy.Total = items.Count;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var kept = ImmichCopyJob.Read(copy.Kept).ToDictionary(k => k.ItemId);
        var copied = new List<ImmichCopiedItem>();
        var refused = new List<ImportedFile>();
        foreach (var item in items)
        {
            if (kept.TryGetValue(item.Id, out var already))
            {
                copied.Add(already);
            }
            else
            {
                var (hearing, file) = await KeepAsync(address, key, item, cancellationToken).ConfigureAwait(false);
                if (hearing is Hearing.Down or Hearing.Refused)
                {
                    await access.HeardAsync(hearing, cancellationToken).ConfigureAwait(false);
                    await FailAsync(copy, Problem(hearing), cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (file is not null && ImmichCopier.IsOfOffer(file))
                {
                    refused.Add(file);
                    copy.Refused = ImmichCopyJob.WriteRefused(refused);
                }

                if (file?.Id is { } keptMedia)
                {
                    copied.Add(new ImmichCopiedItem(item.Id, keptMedia, item.Kind, (int)Math.Ceiling(item.Duration.TotalSeconds), item.TakenAt));
                }
            }

            copy.Items = ImmichCopyJob.Write(copied);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        copy.State = ImmichCopyState.Done;
        copy.CopiedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await TellAsync(copy, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A copy that cannot be made: the contents keep what they show and their window says why.</summary>
    public async Task FailAsync(ImmichCopyJob copy, ImmichCopyProblem problem, CancellationToken cancellationToken)
    {
        copy.State = ImmichCopyState.Failed;
        copy.Problem = problem;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await TellAsync(copy, cancellationToken).ConfigureAwait(false);
    }

    private static ImmichCopyProblem Problem(Hearing hearing) => hearing switch
    {
        Hearing.Missing => ImmichCopyProblem.AlbumGone,
        Hearing.Refused => ImmichCopyProblem.Lost,
        _ => ImmichCopyProblem.Unreachable,
    };

    /// <summary>One item kept with the content; no file when Immich no longer has it, no media in it when it was refused.</summary>
    private async Task<(Hearing Hearing, ImportedFile? File)> KeepAsync(Uri address, string key, ImmichItem item, CancellationToken cancellationToken)
    {
        var video = item.Kind == ImmichItemKind.Video;
        var file = await server.FileAsync(address, key, Guid.Parse(item.Id), video ? ImmichWanted.Original : ImmichWanted.Full, null, cancellationToken)
            .ConfigureAwait(false);
        if (file.Value is not { } content)
        {
            return (file.Hearing, null);
        }

        try
        {
            await using (content.ConfigureAwait(false))
            {
                var kept = await ImmichCopier.KeepAsync(rules, upload => attached.AttachAsync(upload, cancellationToken), item, content, video, cancellationToken)
                    .ConfigureAwait(false);
                return (Hearing.Ok, kept);
            }
        }
        catch (Exception error) when (ImmichHttp.Failed(error) && !cancellationToken.IsCancellationRequested)
        {
            return (Hearing.Down, null);
        }
    }

    private async Task TellAsync(ImmichCopyJob copy, CancellationToken cancellationToken)
    {
        foreach (var listener in services.GetServices<IImmichCopyListener>())
        {
            await listener.CopiedAsync(copy.View(), cancellationToken).ConfigureAwait(false);
        }
    }
}
