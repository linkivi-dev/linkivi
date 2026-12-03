using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Screens;

/// <summary>
/// « Connecter un écran » (spec ecrans.md, rules 2 to 4): the code typed takes the pending request,
/// whose secret hash becomes the screen's token hash, all at once. A new screen shows its playlist
/// without « Publier » (rule 17); a playlist never published is published for it.
/// </summary>
internal sealed class ScreenConnection(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPlaylistPublisher publisher, CodeAttempts attempts,
    IActivityJournal journal, TimeProvider clock)
{
    public async Task<(ScreenOutcome Outcome, Guid ScreenId)> ConnectAsync(
        string? code, string? name, Guid zoneId, Guid? playlistId, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (attempts.IsBlocked(access.AccountId))
        {
            return (ScreenOutcome.TooManyCodes, Guid.Empty);
        }

        if (ScreenService.Check(name, out var trimmed) is { } refused)
        {
            return (refused, Guid.Empty);
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (!snapshot.Zones.Any(z => z.Id == zoneId) || !access.Sees(zoneId))
        {
            return (ScreenOutcome.ZoneRefused, Guid.Empty);
        }

        if (playlistId is not null && snapshot.PlaylistOf(playlistId) is null)
        {
            return (ScreenOutcome.PlaylistRefused, Guid.Empty);
        }

        var now = clock.GetUtcNow();
        var typed = ScreenTokens.Normalize(code);
        var request = typed is null ? null
            : await db.PairingRequests.SingleOrDefaultAsync(r => r.Code == typed && r.ExpiresAt > now, cancellationToken).ConfigureAwait(false);
        if (request is null)
        {
            return (Refuse(), Guid.Empty);
        }

        var screen = new Screen
        {
            Id = Guid.CreateVersion7(),
            Name = trimmed,
            PublishedName = trimmed,
            ZoneId = zoneId,
            PlaylistId = playlistId,
            PublishedPlaylistId = playlistId,
            TokenHash = request.SecretHash,
            PublishedAgenda = Schedules.Agenda.Write(Schedules.PlaylistSchedule.AgendaOf(snapshot.Schedules, Guid.Empty, zoneId, snapshot.Today)),
            PairedAt = now,
            PairedBy = access.AccountId,
        };
        db.PairingRequests.Remove(request);
        db.Screens.Add(screen);
        db.Contacts.Add(new ScreenContact { ScreenId = screen.Id });
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (playlistId is { } chosen && snapshot.PlaylistOf(chosen)?.Revision is null)
            {
                await publisher.PublishAsync([chosen], cancellationToken).ConfigureAwait(false);
            }

            await journal.RecordAsync(new Activity(ActivityKind.ScreenConnected, screen.Name, screen.Id, Zones: [zoneId]), cancellationToken).ConfigureAwait(false);
            return (ScreenOutcome.Done, screen.Id);
        }
        catch (Exception error) when (error is DbUpdateConcurrencyException
            || error is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } })
        {
            db.ChangeTracker.Clear();
            return (ScreenOutcome.CodeInvalid, Guid.Empty);
        }
    }

    private ScreenOutcome Refuse() => attempts.Refuse(access.AccountId) ? ScreenOutcome.TooManyCodes : ScreenOutcome.CodeInvalid;
}
