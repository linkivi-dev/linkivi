using System.Text.Json;
using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>
/// Whether the files chosen changed or are gone (applications.md, rules 124 and 125; ADR 0043): Google is asked again for a file read more than
/// 10 minutes ago, at most <see cref="MaxAsked"/> at a time; what was read before is given when Google cannot be read.
/// </summary>
internal sealed class GoogleFileChecker(GoogleDbContext db, GoogleSession session, IGoogleFileSource source, ISignedInPerson person, TimeProvider clock)
{
    /// <summary>How long what Google said of a file is trusted.</summary>
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    /// <summary>The files asked to Google in one go; the others wait for the next time.</summary>
    public const int MaxAsked = 20;

    /// <summary>The files asked to Google at the same time.</summary>
    public const int AtOnce = 8;

    /// <summary>What Google says of these files; <paramref name="asked"/> by a person, every file is read again, whenever it was read last.</summary>
    public async Task<GoogleFileChecks> CheckAsync(IEnumerable<string> fileIds, CancellationToken cancellationToken, bool asked = false)
    {
        var wanted = fileIds.Distinct().ToList();
        if (person.Organization is null || wanted.Count == 0)
        {
            return new GoogleFileChecks(GoogleReach.Ready, new Dictionary<string, GoogleFileCheck>());
        }

        var account = await db.Accounts.AsNoTracking().Select(a => new { a.LostAt }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var reach = account is null ? GoogleReach.NoAccount : account.LostAt is not null ? GoogleReach.Lost : GoogleReach.Ready;
        var known = await db.Files.Where(f => wanted.Contains(f.FileId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var stale = known.Where(f => asked || now - f.CheckedAt > Fresh).OrderBy(f => f.CheckedAt).Take(asked ? known.Count : MaxAsked).ToList();
        if (reach == GoogleReach.Ready && stale.Count > 0)
        {
            reach = await AskAsync(stale, now, cancellationToken).ConfigureAwait(false);
        }

        return new GoogleFileChecks(reach, known.ToDictionary(f => f.FileId, f => new GoogleFileCheck(f.FileId, f.UpdatedAt, f.Gone)));
    }

    /// <summary>
    /// Asks Google for the files not read lately and keeps what it says; a file it does not answer for is noted as read too, so the next pages
    /// wait 10 minutes before asking again, rather than waiting for Google each time.
    /// </summary>
    private async Task<GoogleReach> AskAsync(List<ChosenFile> stale, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (reach, access) = await session.AccessAsync(cancellationToken).ConfigureAwait(false);
        if (access is null)
        {
            return reach;
        }

        try
        {
            foreach (var some in stale.Chunk(AtOnce))
            {
                await Task.WhenAll(some.Select(file => ReadAsync(file, access, cancellationToken))).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or GoogleAccessException or JsonException
            && !cancellationToken.IsCancellationRequested)
        {
            if (e is GoogleAccessException)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }

            reach = GoogleReach.Down;
        }

        stale.ForEach(f => f.CheckedAt = now);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return reach;
    }

    /// <summary>The slides are read again only when the file changed: one call to Google otherwise.</summary>
    private async Task ReadAsync(ChosenFile file, string access, CancellationToken cancellationToken)
    {
        var changed = await source.ChangedAsync(access, file.FileId, cancellationToken).ConfigureAwait(false);
        if (changed is not null && !file.Gone && changed == file.UpdatedAt)
        {
            return;
        }

        if (changed is not null && await source.FindAsync(access, file.FileId, cancellationToken).ConfigureAwait(false) is { } read)
        {
            file.Take(read);
            return;
        }

        file.Gone = true;
    }
}
