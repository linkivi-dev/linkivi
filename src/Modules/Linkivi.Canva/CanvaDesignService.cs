using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Canva;

/// <summary>
/// The designs of the company's Canva account and their exports (applications.md, rules 88 to 93; ADR 0036): every member sees the exports,
/// every member reads the designs (medias.md, rule 23), the owner, the administrators and the editors export them, while Canva is installed and on.
/// </summary>
internal sealed class CanvaDesignService(
    CanvaDbContext db, CanvaSession session, ICanvaDesignSource source, CanvaExportQueue queue, CanvaDesignChecker checker, CanvaFolders folders,
    ISignedInPerson person, IInstalledApplications applications, TimeProvider clock) : ICanvaDesigns
{
    public async Task<CanvaDesignList> ListAsync(string? search, CancellationToken cancellationToken = default)
    {
        DemandMember();
        return await WithAccessAsync(
            async access => new CanvaDesignList(CanvaReach.Ready, (await source.ListAsync(access, search, cancellationToken).ConfigureAwait(false)).Take(ICanvaDesigns.MaxDesigns).ToList()),
            reach => new CanvaDesignList(reach, []),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<CanvaDesignList> BrowseAsync(string? path, CancellationToken cancellationToken = default)
    {
        DemandMember();
        if (await db.Accounts.AsNoTracking().Select(a => (bool?)a.ReadsFolders).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) == true)
        {
            var opened = await WithAccessAsync<CanvaDesignList?>(
                async access => await folders.OpenAsync(access, path, cancellationToken).ConfigureAwait(false),
                reach => new CanvaDesignList(reach, []),
                cancellationToken).ConfigureAwait(false);
            if (opened is not null)
            {
                return opened;
            }
        }

        var all = await ListAsync(null, cancellationToken).ConfigureAwait(false);
        return all.Reach == CanvaReach.Ready ? all with { FoldersToReconnect = true } : all;
    }

    public async Task<CanvaDesignFound> FindAsync(string designId, CancellationToken cancellationToken = default)
    {
        DemandMember();
        return await WithAccessAsync(
            async access => new CanvaDesignFound(CanvaReach.Ready, await source.FindAsync(access, designId, cancellationToken).ConfigureAwait(false)),
            reach => new CanvaDesignFound(reach, null),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<CanvaExportStart> CopyAsync(string designId, CancellationToken cancellationToken = default)
    {
        var start = await PrepareAsync(designId, false, true, cancellationToken).ConfigureAwait(false);
        if (start.Design is null)
        {
            return start;
        }

        // Asked twice, it is copied once.
        var first = await db.Exports.AsNoTracking()
            .Where(e => e.DesignId == start.Design.Id && e.ToLibrary && (e.State == CanvaExportState.Waiting || e.State == CanvaExportState.Running))
            .OrderBy(e => e.RequestedAt).ThenBy(e => e.Id).Select(e => e.Id).FirstAsync(cancellationToken).ConfigureAwait(false);
        if (first != start.ExportId)
        {
            await db.Exports.Where(e => e.Id == start.ExportId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            return start with { ExportId = first };
        }

        await CanvaLibraryCopies.ReplaceAsync(db, start.Design.Id, cancellationToken).ConfigureAwait(false);
        queue.Enqueue(start.ExportId);
        return start;
    }

    public Task<CanvaExportStart> ExportAsync(string designId, bool animated, CancellationToken cancellationToken = default) =>
        PrepareAsync(designId, animated, false, cancellationToken);

    private async Task<CanvaExportStart> PrepareAsync(string designId, bool animated, bool toLibrary, CancellationToken cancellationToken)
    {
        DemandEdit();
        if (!await applications.IsOnAsync(IInstalledApplications.Canva, cancellationToken).ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Canva is not installed and on for this company.");
        }

        return await WithAccessAsync(
            async access =>
            {
                if (await source.FindAsync(access, designId, cancellationToken).ConfigureAwait(false) is not { } design)
                {
                    return new CanvaExportStart(CanvaReach.Ready, null, Guid.Empty);
                }

                var export = new CanvaExport
                {
                    Id = Guid.CreateVersion7(),
                    DesignId = design.Id,
                    Title = design.Title.Length > CanvaExport.TitleMaxLength ? design.Title[..CanvaExport.TitleMaxLength] : design.Title,
                    IsVideo = ICanvaDesigns.AsVideo(design, animated),
                    ToLibrary = toLibrary,
                    PageCount = ICanvaDesigns.AsVideo(design, animated) ? 1 : design.Pages,
                    RequestedAt = clock.GetUtcNow(),
                    RequestedBy = person.Account!.Id,
                };
                db.Exports.Add(export);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return new CanvaExportStart(CanvaReach.Ready, design, export.Id);
            },
            reach => new CanvaExportStart(reach, null, Guid.Empty),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task StartAsync(Guid exportId, bool keep, CancellationToken cancellationToken = default)
    {
        DemandEdit();
        if (keep)
        {
            queue.Enqueue(exportId);
            return;
        }

        await db.Exports.Where(e => e.Id == exportId && e.State == CanvaExportState.Waiting).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<CanvaDesignChecks> CheckAsync(IEnumerable<string> designIds, CancellationToken cancellationToken = default) =>
        checker.CheckAsync(designIds, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, CanvaExportView>> FindExportsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (person.Organization is null)
        {
            return new Dictionary<Guid, CanvaExportView>();
        }

        var wanted = ids.Distinct().ToList();
        return (await db.Exports.AsNoTracking().Where(e => wanted.Contains(e.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToDictionary(e => e.Id, e => e.View());
    }

    /// <summary>A call to Canva with an access token: one more try with a new token when Canva refuses the one kept; Canva not answering is « Down ».</summary>
    private async Task<T> WithAccessAsync<T>(Func<string, Task<T>> call, Func<CanvaReach, T> without, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var (reach, access) = await session.AccessAsync(cancellationToken).ConfigureAwait(false);
            if (access is null)
            {
                return without(reach);
            }

            try
            {
                return await call(access).ConfigureAwait(false);
            }
            catch (CanvaAccessException) when (attempt == 1)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or CanvaAccessException or System.Text.Json.JsonException
                && !cancellationToken.IsCancellationRequested)
            {
                return without(CanvaReach.Down);
            }
        }
    }

    private void DemandMember()
    {
        if (person.Organization is null || person.Account is null)
        {
            throw new UnauthorizedAccessException("Only members read the Canva designs.");
        }
    }

    private void DemandEdit()
    {
        if (person.Organization?.CanEdit != true || person.Account is null)
        {
            throw new UnauthorizedAccessException("Viewers do not add Canva designs.");
        }
    }
}
