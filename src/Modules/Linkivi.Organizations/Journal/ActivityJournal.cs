using Linkivi.Accounts.Contracts;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Journal;

/// <summary>
/// The activity on media, lists and screens, written by their modules into the journal (spec accueil.md, rules 11
/// to 13). Unlike the lines about members, a line is saved after the change it describes, by a context of its own.
/// </summary>
internal sealed class ActivityJournal(
    OrganizationsDbContext db, ISignedInPerson person, ICurrentOrganization organization, IAccountDirectory accounts, TimeProvider clock) : IActivityJournal
{
    /// <summary>The most media an import line keeps as thumbnails.</summary>
    public const int MaxThumbnails = 4;

    private static readonly JournalAction[] Activities = Enum.GetValues<ActivityKind>().Select(Action).ToArray();

    public async Task RecordAsync(Activity activity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(activity);
        if ((person.Organization is not null ? person.Account?.Id : activity.Actor) is not { } actor || organization.OrganizationId is null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        if (activity.Kind is ActivityKind.MediaImported or ActivityKind.PlaylistChanged
            && await LatestAsync(actor, now, cancellationToken).ConfigureAwait(false) is { } latest
            && Merge(latest, activity, now))
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        db.JournalEntries.Add(new JournalEntry
        {
            Id = Guid.CreateVersion7(),
            At = now,
            ActorId = actor,
            Action = Action(activity.Kind),
            Details = new JournalDetails
            {
                Name = activity.Name,
                Subject = activity.Subject,
                Media = activity.Media?.Take(MaxThumbnails).ToList(),
                ZoneIds = activity.Zones?.Distinct().ToList(),
                Count = activity.Count,
                When = activity.When,
            },
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ActivityLine>> RecentAsync(int count, CancellationToken cancellationToken = default)
    {
        if (person.Organization is not { } membership)
        {
            return [];
        }

        var sees = membership.AllZones || membership.Role.ManagesOrganization();
        var zones = (membership.ZoneIds ?? []).ToHashSet();
        var since = clock.GetUtcNow() - JournalEntry.KeptFor;
        var lines = new List<JournalEntry>();
        var skip = 0;
        const int Batch = 100;
        while (lines.Count < count)
        {
            var batch = await db.JournalEntries.AsNoTracking().Where(e => e.At >= since && Activities.Contains(e.Action))
                .OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
                .Skip(skip).Take(Batch).ToListAsync(cancellationToken).ConfigureAwait(false);
            lines.AddRange(batch.Where(e => e.Details.ZoneIds is not { Count: > 0 } screens || sees || screens.Any(zones.Contains)));
            if (batch.Count < Batch)
            {
                break;
            }

            skip += Batch;
        }

        var shown = lines.Take(count).ToList();
        var people = await accounts.FindAsync(shown.Select(e => e.ActorId), cancellationToken).ConfigureAwait(false);
        return shown.Select(e => new ActivityLine(
                e.At, e.ActorId, people.GetValueOrDefault(e.ActorId)?.DisplayName, Enum.Parse<ActivityKind>(e.Action.ToString()),
                e.Details.Name ?? "", e.Details.Subject, e.Details.Count ?? 1, e.Details.Media ?? [], e.Details.When))
            .ToList();
    }

    private static JournalAction Action(ActivityKind kind) => Enum.Parse<JournalAction>(kind.ToString());

    /// <summary>The person's latest import or list line of the last minutes, which a new one may join.</summary>
    private Task<JournalEntry?> LatestAsync(Guid actor, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now - IActivityJournal.MergedWithin;
        JournalAction[] mergeable = [JournalAction.MediaImported, JournalAction.PlaylistCreated, JournalAction.PlaylistChanged];
        return db.JournalEntries.Where(e => e.ActorId == actor && e.At >= since && mergeable.Contains(e.Action))
            .OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Whether the activity joins <paramref name="latest"/> instead of making a line (rule 12).</summary>
    private static bool Merge(JournalEntry latest, Activity activity, DateTimeOffset now)
    {
        var details = latest.Details;
        if (activity.Kind == ActivityKind.MediaImported && latest.Action == JournalAction.MediaImported)
        {
            latest.At = now;
            latest.Details = details with
            {
                Count = (details.Count ?? 1) + activity.Count,
                Media = (activity.Media ?? []).Concat(details.Media ?? []).Distinct().Take(MaxThumbnails).ToList(),
            };
            return true;
        }

        if (activity.Kind != ActivityKind.PlaylistChanged || details.Subject != activity.Subject)
        {
            return false;
        }

        if (latest.Action == JournalAction.PlaylistChanged)
        {
            latest.At = now;
        }

        latest.Details = details with { Name = activity.Name };
        return true;
    }
}
