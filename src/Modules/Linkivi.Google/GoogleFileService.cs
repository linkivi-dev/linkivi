using System.Text.Json;
using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>
/// The files the company chose and the copies of its presentations and of its documents (applications.md, rules 122 to 124, 128 and 129; ADR 0043): every member sees them, the owner, the
/// administrators and the editors choose and copy them, while the Google application of the file is installed and on.
/// </summary>
internal sealed class GoogleFileService(
    GoogleDbContext db, GoogleSession session, IGoogleFileSource source, GoogleCopyQueue queue, GoogleFileChecker checker, ISignedInPerson person,
    IInstalledApplications applications, TimeProvider clock) : IGoogleFiles
{
    /// <summary>The files kept in one go: what a person ticks in Google's window, never a flood of ids.</summary>
    private const int MaxChosen = 50;

    public async Task<GoogleFileList> ListAsync(GoogleFileKind kind, CancellationToken cancellationToken = default)
    {
        DemandMember();
        var ids = await db.Files.Where(f => !f.Gone && f.Kind == kind).OrderBy(f => f.CheckedAt).Select(f => f.FileId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var reach = ids.Count > 0
            ? (await checker.CheckAsync(ids, cancellationToken).ConfigureAwait(false)).Reach
            : (await session.AccessAsync(cancellationToken).ConfigureAwait(false)).Reach;
        var files = await db.Files.AsNoTracking().Where(f => !f.Gone && f.Kind == kind).OrderByDescending(f => f.ChosenAt).ThenBy(f => f.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new GoogleFileList(reach, files.Select(f => f.View()).ToList());
    }

    public async Task<GoogleChosen> KeepAsync(GoogleFileKind kind, IEnumerable<string> fileIds, CancellationToken cancellationToken = default)
    {
        await DemandEditAsync(GoogleApplications.Of(kind), cancellationToken).ConfigureAwait(false);
        var wanted = fileIds.Where(id => id.Length is > 0 and <= GoogleAccount.IdMaxLength).Distinct().Take(MaxChosen).ToList();
        return await WithAccessAsync(
            async access =>
            {
                var read = new List<GoogleFound>();
                foreach (var id in wanted)
                {
                    if (await source.FindAsync(access, id, cancellationToken).ConfigureAwait(false) is { } found && found.Kind == kind)
                    {
                        read.Add(found);
                    }
                }

                try
                {
                    await KeepAsync(read, cancellationToken).ConfigureAwait(false);
                }
                catch (DbUpdateException)
                {
                    // Another editor kept the same file at the same moment: it is known now.
                    db.ChangeTracker.Clear();
                    await KeepAsync(read, cancellationToken).ConfigureAwait(false);
                }

                return new GoogleChosen(GoogleReach.Ready, read.Select(p => p.Id).ToList(), wanted.Count - read.Count);
            },
            reach => new GoogleChosen(reach, [], 0),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<GoogleCopyStart> CopyAsync(string fileId, CancellationToken cancellationToken = default)
    {
        await DemandEditAsync(null, cancellationToken).ConfigureAwait(false);
        if (await db.Files.SingleOrDefaultAsync(f => f.FileId == fileId && f.Kind != GoogleFileKind.Sheets, cancellationToken).ConfigureAwait(false) is not { } file)
        {
            return new GoogleCopyStart(GoogleReach.Ready, null, Guid.Empty);
        }

        await DemandEditAsync(GoogleApplications.Of(file.Kind), cancellationToken).ConfigureAwait(false);

        return await WithAccessAsync(
            async access =>
            {
                var read = await source.FindAsync(access, fileId, cancellationToken).ConfigureAwait(false);
                if (read is null)
                {
                    file.Gone = true;
                    await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    return new GoogleCopyStart(GoogleReach.Ready, null, Guid.Empty);
                }

                file.Take(read);
                file.CheckedAt = clock.GetUtcNow();
                var copy = new GoogleCopy
                {
                    Id = Guid.CreateVersion7(),
                    FileId = fileId,
                    Kind = file.Kind,
                    SlideCount = read.Slides.Count,
                    RequestedAt = clock.GetUtcNow(),
                    RequestedBy = person.Account!.Id,
                };
                db.Copies.Add(copy);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return new GoogleCopyStart(GoogleReach.Ready, file.View(), copy.Id);
            },
            reach => new GoogleCopyStart(reach, null, Guid.Empty),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task StartAsync(Guid copyId, bool keep, CancellationToken cancellationToken = default)
    {
        await DemandEditAsync(null, cancellationToken).ConfigureAwait(false);
        if (keep)
        {
            queue.Enqueue(copyId);
            return;
        }

        await db.Copies.Where(c => c.Id == copyId && c.State == GoogleCopyState.Waiting).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<GoogleFileChecks> CheckAsync(IEnumerable<string> fileIds, CancellationToken cancellationToken = default) =>
        checker.CheckAsync(fileIds, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, GoogleCopyView>> FindCopiesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var wanted = ids.Distinct().ToList();
        return person.Organization is null || wanted.Count == 0
            ? new Dictionary<Guid, GoogleCopyView>()
            : (await db.Copies.AsNoTracking().Where(c => wanted.Contains(c.Id)).ToListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(c => c.Id, c => c.View());
    }

    /// <summary>The access token Google's window needs to show the files of the company's account (ADR 0043); null when Google cannot be read.</summary>
    public async Task<(GoogleReach Reach, string? Access)> PickerAccessAsync(CancellationToken cancellationToken)
    {
        await DemandEditAsync(null, cancellationToken).ConfigureAwait(false);
        return await session.AccessAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The thumbnail of a file the company chose; null when it did not, or when Google has none or cannot be read.</summary>
    public async Task<Stream?> ThumbnailAsync(string fileId, CancellationToken cancellationToken)
    {
        DemandMember();
        return await db.Files.AnyAsync(f => f.FileId == fileId && !f.Gone, cancellationToken).ConfigureAwait(false)
            ? await WithAccessAsync(access => source.ThumbnailAsync(access, fileId, cancellationToken), _ => null, cancellationToken).ConfigureAwait(false)
            : null;
    }

    private async Task KeepAsync(List<GoogleFound> read, CancellationToken cancellationToken)
    {
        var ids = read.Select(p => p.Id).ToList();
        var known = await db.Files.Where(f => ids.Contains(f.FileId)).ToDictionaryAsync(f => f.FileId, cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        foreach (var found in read)
        {
            if (!known.TryGetValue(found.Id, out var file))
            {
                file = new ChosenFile { FileId = found.Id };
                db.Files.Add(file);
            }

            file.Take(found);
            (file.ChosenAt, file.CheckedAt) = (now, now);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A call to Google with an access token: one more try with a new token when Google refuses the one kept; Google not answering is « Down ».</summary>
    private async Task<T> WithAccessAsync<T>(Func<string, Task<T>> call, Func<GoogleReach, T> without, CancellationToken cancellationToken)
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
            catch (GoogleAccessException) when (attempt == 1)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or GoogleAccessException or GoogleFileRefusedException or JsonException
                && !cancellationToken.IsCancellationRequested)
            {
                return without(GoogleReach.Down);
            }
        }
    }

    private void DemandMember()
    {
        if (person.Organization is null || person.Account is null)
        {
            throw new UnauthorizedAccessException("Only members read the Google files.");
        }
    }

    /// <summary>For editors and above, while <paramref name="application"/>, or any Google application when null, is installed and on.</summary>
    private async Task DemandEditAsync(string? application, CancellationToken cancellationToken)
    {
        if (person.Organization?.CanEdit != true || person.Account is null)
        {
            throw new UnauthorizedAccessException("Viewers do not add Google files.");
        }

        if (application is null
            ? !await applications.AnyGoogleOnAsync(cancellationToken).ConfigureAwait(false)
            : !await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("This Google application is not installed and on for this company.");
        }
    }
}
