using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens;

/// <summary>Whether the « Publier » button and the mark of the Écrans menu show (spec ecrans.md, rules 17 and 18).</summary>
public interface IScreenPublication
{
    /// <summary>True when the person may publish and a screen of their zones has something waiting.</summary>
    Task<bool> HasPendingAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// « Publier » of the Screens page (rule 17): every screen of the person's zones with something waiting
/// gets its name, playlist and format, and the playlists they show are published; the devices are told at once.
/// </summary>
internal sealed class ScreenPublishing(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPlaylistPublisher publisher, ScreenSignals signals,
    IActivityJournal journal) : IScreenPublication
{
    public async Task<bool> HasPendingAsync(CancellationToken cancellationToken = default)
    {
        if (!access.CanEdit)
        {
            return false;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return screens.Any(s => access.Sees(snapshot.ZoneOf(s)) && snapshot.IsPending(s));
    }

    /// <summary>
    /// The number of screens published. Refused for an editor when a playlist to publish is also shown
    /// outside their zones (Outside names that screen).
    /// </summary>
    public async Task<(ScreenOutcome Outcome, int Published, string? Outside)> PublishAsync(CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.ToListAsync(cancellationToken).ConfigureAwait(false);
        var pending = screens.Where(s => access.Sees(snapshot.ZoneOf(s)) && snapshot.IsPending(s)).ToList();
        if (pending.Count == 0)
        {
            return (ScreenOutcome.NothingToPublish, 0, null);
        }

        var playlists = pending.Select(s => s.PlaylistId).OfType<Guid>().Where(id => snapshot.PlaylistOf(id)?.ToPublish == true).ToHashSet();
        if (screens.FirstOrDefault(s => !access.Sees(snapshot.ZoneOf(s))
            && (playlists.Contains(s.PlaylistId ?? Guid.Empty) || playlists.Contains(s.PublishedPlaylistId ?? Guid.Empty))) is { } outside)
        {
            return (ScreenOutcome.OutOfScope, 0, outside.Name);
        }

        var before = screens.ToDictionary(s => s.Id, snapshot.RevisionOf);
        pending.ForEach(s => s.Publish());
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return (ScreenOutcome.Changed, 0, null);
        }

        // The playlists are frozen once the screens are saved: a refused save leaves them waiting, still to publish.
        await publisher.PublishAsync(playlists, cancellationToken).ConfigureAwait(false);

        var after = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        foreach (var screen in screens)
        {
            if (after.RevisionOf(screen) is var revision && revision != before[screen.Id])
            {
                signals.Notify(screen.Id, revision);
            }
        }

        await journal.RecordAsync(
            new Activity(ActivityKind.ScreensPublished, pending[0].Name, Zones: pending.Select(snapshot.ZoneOf).ToList(), Count: pending.Count),
            cancellationToken).ConfigureAwait(false);
        return (ScreenOutcome.Done, pending.Count, null);
    }

    /// <summary>The state of the screens the person sees, for the Screens page refreshed while open (rule 8).</summary>
    public async Task<IReadOnlyList<ScreenLive>> LiveAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var screens = await db.Screens.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var contacts = await db.Contacts.AsNoTracking().ToDictionaryAsync(c => c.ScreenId, cancellationToken).ConfigureAwait(false);
        return screens.Where(s => access.Sees(snapshot.ZoneOf(s)))
            .Select(s =>
            {
                var contact = contacts.GetValueOrDefault(s.Id);
                return new ScreenLive(s.Id, snapshot.StateOf(s, contact), new DeviceView(contact?.LastSeenAt, contact?.PlayerType, contact?.PlayerVersion));
            })
            .ToList();
    }
}
