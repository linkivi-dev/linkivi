using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Management;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Journal;

/// <summary>A journal line ready to show: the time in the organization's zone, the names of now.</summary>
internal sealed record JournalLine(DateTime LocalAt, Guid ActorId, JournalAction Action, Guid? TargetId, JournalDetails Details, DateTime? LocalWhen = null);

internal sealed record JournalView(
    IReadOnlyList<JournalLine> Lines, bool HasMore, string TimeZone, DateTime LocalNow, IReadOnlyDictionary<Guid, AccountSummary> People);

/// <summary>The journal of the current organization, newest first (rule 23).</summary>
internal sealed class JournalReader(OrganizationsDbContext db, OrganizationAccess access, IAccountDirectory accounts, TimeProvider clock)
{
    public const int PageSize = 50;
    public const int MaxLines = 1000;

    public async Task<JournalView> ReadAsync(int count, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        count = Math.Clamp(count, PageSize, MaxLines);
        var timeZone = await db.Organizations.Select(o => o.TimeZone).SingleAsync(cancellationToken).ConfigureAwait(false);
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var found) ? found : TimeZoneInfo.Utc;
        var since = clock.GetUtcNow() - JournalEntry.KeptFor;
        var entries = await db.JournalEntries.Where(e => e.At >= since)
            .OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
            .Take(count + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        var shown = entries.Take(count).ToList();
        var ids = shown.Select(e => e.ActorId)
            .Concat(shown.Where(e => e.TargetId is not null).Select(e => e.TargetId!.Value))
            .Concat(shown.SelectMany(e => e.Details.Accounts ?? []));
        var people = await accounts.FindAsync(ids, cancellationToken).ConfigureAwait(false);
        return new JournalView(
            shown.Select(e => new JournalLine(
                TimeZoneInfo.ConvertTime(e.At, zone).DateTime, e.ActorId, e.Action, e.TargetId, e.Details,
                e.Details.When is { } when ? TimeZoneInfo.ConvertTime(when, zone).DateTime : null)).ToList(),
            entries.Count > count,
            zone == TimeZoneInfo.Utc ? TimeZones.Utc : timeZone,
            TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime,
            people);
    }
}
