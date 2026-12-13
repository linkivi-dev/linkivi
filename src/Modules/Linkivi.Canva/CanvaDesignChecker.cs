using System.Text.Json;
using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Canva;

/// <summary>
/// Whether the designs of the contents changed or left the account (applications.md, rules 92 and 94; ADR 0037): Canva is asked again for a
/// design read more than 10 minutes ago, at most <see cref="MaxAsked"/> at a time; what was read before is given when Canva cannot be read.
/// </summary>
internal sealed class CanvaDesignChecker(CanvaDbContext db, CanvaSession session, ICanvaDesignSource source, ISignedInPerson person, TimeProvider clock)
{
    /// <summary>How long what Canva said of a design is trusted.</summary>
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    /// <summary>The designs asked to Canva in one go; the others wait for the next time the list is opened.</summary>
    public const int MaxAsked = 20;

    public async Task<CanvaDesignChecks> CheckAsync(IEnumerable<string> designIds, CancellationToken cancellationToken)
    {
        var wanted = designIds.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
        if (person.Organization is null || wanted.Count == 0)
        {
            return new CanvaDesignChecks(CanvaReach.Ready, new Dictionary<string, CanvaDesignCheck>());
        }

        var account = await db.Accounts.AsNoTracking().Select(a => new { a.LostAt }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var reach = account is null ? CanvaReach.NoAccount : account.LostAt is not null ? CanvaReach.Lost : CanvaReach.Ready;
        var known = await db.DesignChecks.Where(c => wanted.Contains(c.DesignId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var stale = wanted.Where(id => known.Find(c => c.DesignId == id) is not { } check || now - check.CheckedAt > Fresh).Take(MaxAsked).ToList();
        if (reach == CanvaReach.Ready && stale.Count > 0)
        {
            reach = await AskAsync(stale, known, now, cancellationToken).ConfigureAwait(false);
        }

        return new CanvaDesignChecks(reach, known.ToDictionary(c => c.DesignId, c => new CanvaDesignCheck(c.DesignId, c.UpdatedAt, c.Gone)));
    }

    /// <summary>Asks Canva for the designs not read lately and keeps what it says; stops at the first design Canva does not answer for.</summary>
    private async Task<CanvaReach> AskAsync(List<string> stale, List<CheckedDesign> known, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var (reach, access) = await session.AccessAsync(cancellationToken).ConfigureAwait(false);
        if (access is null)
        {
            return reach;
        }

        try
        {
            foreach (var id in stale)
            {
                var design = await source.FindAsync(access, id, cancellationToken).ConfigureAwait(false);
                var check = Checked(id, known, now);
                (check.UpdatedAt, check.Gone) = (design?.UpdatedAt ?? check.UpdatedAt, design is null);
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or CanvaAccessException or JsonException
            && !cancellationToken.IsCancellationRequested)
        {
            if (e is CanvaAccessException)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }

            reach = CanvaReach.Down;
            stale.ForEach(id => Checked(id, known, now));
        }

        await SaveAsync(cancellationToken).ConfigureAwait(false);
        return reach;
    }

    /// <summary>
    /// The reading of a design, noted at <paramref name="now"/> even when Canva did not answer: the next pages wait 10 minutes before
    /// asking again, rather than waiting for Canva each time.
    /// </summary>
    private CheckedDesign Checked(string id, List<CheckedDesign> known, DateTimeOffset now)
    {
        if (known.Find(c => c.DesignId == id) is not { } check)
        {
            check = new CheckedDesign { DesignId = id };
            db.DesignChecks.Add(check);
            known.Add(check);
        }

        check.CheckedAt = now;
        return check;
    }

    /// <summary>Two pages that read the same designs at once: the second one's reading is dropped, the first one's is kept.</summary>
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }
    }
}
