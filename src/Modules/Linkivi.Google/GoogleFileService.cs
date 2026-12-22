using System.Text.Json;
using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>
/// The files the company chose and the copies of its presentations, of its documents and of its files of Google Drive (applications.md, rules 122 to 124 and 128 to 130; ADR 0043): every member sees them, the owner, the
/// administrators and the editors choose and copy them, while the Google application of the file is installed and on.
/// </summary>
internal sealed class GoogleFileService(
    GoogleDbContext db, GoogleSession session, IGoogleFileSource source, GoogleCopyQueue queue, GoogleFileChecker checker, ISignedInPerson person,
    IInstalledApplications applications, TimeProvider clock) : IGoogleFiles
{
    /// <summary>The files kept in one go: what a person ticks in Google's window, never a flood of ids.</summary>
    private const int MaxChosen = 100;

    public async Task<GoogleFileList> ListAsync(IReadOnlyCollection<GoogleFileKind> kinds, CancellationToken cancellationToken = default)
    {
        DemandMember();
        var ids = await db.Files.Where(f => !f.Gone && !f.Removed && kinds.Contains(f.Kind)).OrderBy(f => f.CheckedAt).Select(f => f.FileId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var reach = ids.Count > 0
            ? (await checker.CheckAsync(ids, cancellationToken).ConfigureAwait(false)).Reach
            : (await session.AccessAsync(cancellationToken).ConfigureAwait(false)).Reach;
        var files = await db.Files.AsNoTracking().Where(f => !f.Gone && !f.Removed && kinds.Contains(f.Kind)).OrderByDescending(f => f.ChosenAt).ThenBy(f => f.Name)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new GoogleFileList(reach, files.Select(f => f.View()).ToList());
    }

    public async Task<GoogleChosen> KeepAsync(IReadOnlyCollection<GoogleFileKind> kinds, IEnumerable<string> fileIds, CancellationToken cancellationToken = default)
    {
        foreach (var kind in kinds)
        {
            await DemandEditAsync(GoogleApplications.Of(kind), cancellationToken).ConfigureAwait(false);
        }

        var picked = fileIds.Where(id => id.Length is > 0 and <= GoogleAccount.IdMaxLength).Distinct().ToList();
        var wanted = picked.Take(MaxChosen).ToList();
        return await WithAccessAsync(
            async access =>
            {
                var read = new List<GoogleFound>();
                foreach (var some in wanted.Chunk(GoogleFileChecker.AtOnce))
                {
                    var found = await Task.WhenAll(some.Select(id => source.FindAsync(access, id, cancellationToken))).ConfigureAwait(false);
                    read.AddRange(found.OfType<GoogleFound>().Where(f => kinds.Contains(f.Kind)));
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

                return new GoogleChosen(GoogleReach.Ready, read.Select(p => p.Id).ToList(), picked.Count - read.Count);
            },
            reach => new GoogleChosen(reach, [], 0),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RemoveAsync(string fileId, CancellationToken cancellationToken = default)
    {
        await DemandEditAsync(null, cancellationToken).ConfigureAwait(false);
        return await db.Files.Where(f => f.FileId == fileId && !f.Removed).ExecuteUpdateAsync(s => s.SetProperty(f => f.Removed, true), cancellationToken).ConfigureAwait(false) > 0;
    }

    public async Task<GoogleCopyStart?> CopyToLibraryAsync(string fileId, CancellationToken cancellationToken = default)
    {
        await DemandEditAsync(null, cancellationToken).ConfigureAwait(false);
        var file = await db.Files.AsNoTracking().SingleOrDefaultAsync(f => f.FileId == fileId && !f.Removed && f.Kind != GoogleFileKind.Sheets, cancellationToken).ConfigureAwait(false);
        if (file is null)
        {
            return null;
        }

        // Asked twice, it is copied once.
        if (await RunningAsync().ConfigureAwait(false) is { } already)
        {
            return already;
        }

        GoogleCopyStart start;
        try
        {
            start = await CopyAsync(fileId, toLibrary: true, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Another editor asked for it while Google was answering.
            db.ChangeTracker.Clear();
            if (await RunningAsync().ConfigureAwait(false) is { } same)
            {
                return same;
            }

            throw;
        }

        if (start.File is not null)
        {
            queue.Enqueue(start.CopyId, file.Kind);
        }

        return start;

        async Task<GoogleCopyStart?> RunningAsync() =>
            await db.Copies.AsNoTracking().Where(c => c.FileId == fileId && c.ToLibrary && (c.State == GoogleCopyState.Waiting || c.State == GoogleCopyState.Running))
                .Select(c => (Guid?)c.Id).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } id ? new GoogleCopyStart(GoogleReach.Ready, file.View(), id) : null;
    }

    public async Task<GoogleCopyProblem> LastLibraryCopyAsync(string fileId, CancellationToken cancellationToken = default) =>
        await db.Copies.AsNoTracking().Where(c => c.FileId == fileId && c.ToLibrary).OrderByDescending(c => c.RequestedAt).Select(c => c.Problem)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    public Task<GoogleCopyStart> CopyAsync(string fileId, CancellationToken cancellationToken = default) => CopyAsync(fileId, toLibrary: false, cancellationToken);

    private async Task<GoogleCopyStart> CopyAsync(string fileId, bool toLibrary, CancellationToken cancellationToken)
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
                    ToLibrary = toLibrary,
                    SlideCount = read.Slides.Count,
                    RequestedAt = clock.GetUtcNow(),
                    RequestedBy = person.Account!.Id,
                };
                if (toLibrary && await db.Copies.AsNoTracking().Where(c => c.FileId == fileId && c.ToLibrary).OrderByDescending(c => c.RequestedAt).FirstOrDefaultAsync(cancellationToken)
                    .ConfigureAwait(false) is { State: GoogleCopyState.Failed } failed)
                {
                    // It goes on from the images the failed copy left in the library.
                    (copy.Slides, copy.FileUpdatedAt) = (failed.Slides, failed.FileUpdatedAt);
                }

                db.Copies.Add(copy);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return new GoogleCopyStart(GoogleReach.Ready, file.View(), copy.Id);
            },
            reach => new GoogleCopyStart(reach, null, Guid.Empty),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GoogleCopyStart>> CopyManyAsync(IReadOnlyCollection<string> fileIds, CancellationToken cancellationToken = default)
    {
        await DemandEditAsync(GoogleApplications.Of(GoogleFileKind.Drive), cancellationToken).ConfigureAwait(false);
        var files = await db.Files.AsNoTracking().Where(f => fileIds.Contains(f.FileId) && f.Kind == GoogleFileKind.Drive && !f.Gone)
            .ToDictionaryAsync(f => f.FileId, cancellationToken).ConfigureAwait(false);
        var starts = new List<GoogleCopyStart>();
        foreach (var file in fileIds.Distinct().Where(files.ContainsKey).Select(id => files[id]))
        {
            var copy = new GoogleCopy
            {
                Id = Guid.CreateVersion7(),
                FileId = file.FileId,
                Kind = GoogleFileKind.Drive,
                RequestedAt = clock.GetUtcNow(),
                RequestedBy = person.Account!.Id,
            };
            db.Copies.Add(copy);
            starts.Add(new GoogleCopyStart(GoogleReach.Ready, file.View(), copy.Id));
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return starts;
    }

    public async Task StartAsync(IReadOnlyCollection<Guid> copyIds, bool keep, CancellationToken cancellationToken = default)
    {
        await DemandEditAsync(null, cancellationToken).ConfigureAwait(false);
        if (keep)
        {
            var kinds = await db.Copies.AsNoTracking().Where(c => copyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Kind, cancellationToken).ConfigureAwait(false);
            foreach (var id in copyIds.Where(kinds.ContainsKey))
            {
                queue.Enqueue(id, kinds[id]);
            }

            return;
        }

        await db.Copies.Where(c => copyIds.Contains(c.Id) && c.State == GoogleCopyState.Waiting).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<GoogleFileChecks> CheckAsync(IEnumerable<string> fileIds, bool now = false, CancellationToken cancellationToken = default) =>
        checker.CheckAsync(fileIds, cancellationToken, now);

    public async Task<IReadOnlyDictionary<Guid, GoogleCopyView>> FindCopiesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var wanted = ids.Distinct().ToList();
        return wanted.Count == 0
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
    public async Task<Stream?> ThumbnailAsync(string fileId, bool large, CancellationToken cancellationToken)
    {
        DemandMember();
        return await db.Files.AnyAsync(f => f.FileId == fileId && !f.Gone, cancellationToken).ConfigureAwait(false)
            ? await WithAccessAsync(access => source.ThumbnailAsync(access, fileId, large, cancellationToken), _ => null, cancellationToken).ConfigureAwait(false)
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
            (file.ChosenAt, file.CheckedAt, file.Removed) = (now, now, false);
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
