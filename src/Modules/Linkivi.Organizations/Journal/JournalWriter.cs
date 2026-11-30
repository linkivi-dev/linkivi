using Linkivi.Accounts.Contracts;

namespace Linkivi.Organizations.Journal;

/// <summary>
/// Adds journal lines to the changes in progress, so that a line is saved with the change it
/// describes, or not at all.
/// </summary>
internal sealed class JournalWriter(OrganizationsDbContext db, ISignedInPerson person, TimeProvider clock)
{
    /// <summary>A line by the signed-in person; <paramref name="target"/> is the member's account it is about.</summary>
    public void Add(JournalAction action, Guid? target = null, JournalDetails? details = null, Guid? actor = null) =>
        db.JournalEntries.Add(new JournalEntry
        {
            Id = Guid.CreateVersion7(),
            At = clock.GetUtcNow(),
            ActorId = actor ?? person.Account?.Id ?? throw new InvalidOperationException("Nobody to record as the author."),
            Action = action,
            TargetId = target,
            Details = details ?? new JournalDetails(),
        });

    /// <summary>A scope with the names its zones have now.</summary>
    public static JournalScope Scope(bool allZones, IEnumerable<Guid> zoneIds, IReadOnlyDictionary<Guid, string> zones) =>
        new(allZones, allZones ? [] : Management.MemberService.ZoneNames(zoneIds, zones));
}
