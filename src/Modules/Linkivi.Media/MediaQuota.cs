using System.Collections.Concurrent;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Media;

/// <summary>
/// What the library holds against the limits of the offer (facturation.md, rules 2 and 4): the media shown, and the bytes of every stored
/// file, the image kept behind a retouch included. A video counts the size of the file sent until its conversion ends.
/// </summary>
public sealed record MediaUse(PlanLimits Limits, int Count, long Bytes)
{
    /// <summary>Why a new media of <paramref name="length"/> bytes would go past the offer; null when it fits.</summary>
    internal ImportRefusal? Refusal(long length, bool counted = true) =>
        counted && PlanLimits.Full(Limits.MediaCount, Count) ? ImportRefusal.MediaLimit
        : Limits.MediaBytes is { } most && Bytes + length > most ? ImportRefusal.LibraryFull
        : null;

    /// <summary>From 80 % of a limit the page warns (rule 4).</summary>
    public bool Warns => PlanLimits.Share(Limits.MediaBytes, Bytes) >= 0.8 || PlanLimits.Share(Limits.MediaCount, Count) >= 0.8;

    public bool Limited => Limits.MediaBytes is not null || Limits.MediaCount is not null;
}

internal sealed class MediaQuota(MediaDbContext db, IPlanLimits plans, Linkivi.Modularity.ICurrentOrganization organization)
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Gates = new();

    public async Task<MediaUse> UseAsync(CancellationToken cancellationToken = default)
    {
        var limits = await plans.CurrentAsync(cancellationToken).ConfigureAwait(false);
        var count = await db.Items.CountAsync(i => i.ReplacedById == null, cancellationToken).ConfigureAwait(false);
        var bytes = await db.Items.SumAsync(i => i.Size > 0 ? i.Size : i.SourceSize ?? 0, cancellationToken).ConfigureAwait(false);
        return new MediaUse(limits, count, bytes);
    }

    /// <summary>One addition at a time per organization, so that two imports together cannot go past the offer.</summary>
    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        var gate = Gates.GetOrAdd(organization.OrganizationId ?? Guid.Empty, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Release(gate);
    }

    private sealed class Release(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }
}
