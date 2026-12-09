using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Screens;

/// <summary>
/// « Connecter un écran » (spec ecrans.md, rules 2 to 4): the code is checked as soon as it is typed, then taken with the pending request,
/// whose secret hash becomes the screen's token hash, all at once. A new screen shows its playlist
/// without « Publier » (rule 17); a playlist never published is published for it.
/// </summary>
internal sealed class ScreenConnection(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IPlaylistPublisher publisher, IPublishedPlaylists playlists,
    CodeAttempts attempts, IActivityJournal journal, ScreenSignals signals, IPlanLimits plans, TimeProvider clock)
{
    /// <summary>
    /// The code at its 6th digit, without taking it (rule 3): found with what the device said about itself, or refused.
    /// A refused code counts towards the 10 allowed in 10 minutes.
    /// </summary>
    public async Task<CodeCheck> CheckAsync(string? code, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (attempts.IsBlocked(access.AccountId))
        {
            return CodeCheck.Stopped;
        }

        var now = clock.GetUtcNow();
        var typed = ScreenTokens.Normalize(code);
        var request = typed is null ? null
            : await db.PairingRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Code == typed && r.ExpiresAt > now, cancellationToken).ConfigureAwait(false);
        if (request is null)
        {
            return Refuse() == ScreenOutcome.TooManyCodes ? CodeCheck.Stopped : CodeCheck.Refused;
        }

        return new CodeCheck(true, false, request.Device, request.Width, request.Height);
    }

    /// <summary>
    /// What the window proposes (rule 2): a name for each zone the person sees, « Hall 1 » or the first number free in it,
    /// and for each published playlist its first image or video and its number of contents.
    /// </summary>
    public async Task<ConnectOptions> OptionsAsync(CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        var names = await db.Screens.AsNoTracking().Select(s => new { s.ZoneId, s.Name }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var proposed = snapshot.Zones.Where(z => access.Sees(z.Id)).ToDictionary(
            z => z.Id,
            z =>
            {
                var taken = names.Where(n => n.ZoneId == z.Id).Select(n => n.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
                var prefix = z.Name.Length > Screen.NameMaxLength - 4 ? z.Name[..(Screen.NameMaxLength - 4)] : z.Name;
                return Enumerable.Range(1, taken.Count + 1).Select(n => $"{prefix} {n}").First(n => !taken.Contains(n));
            });
        var looks = new Dictionary<Guid, PlaylistLook>();
        foreach (var playlist in snapshot.Playlists.Where(p => p.Revision is not null))
        {
            if (await playlists.FindAsync(playlist.Id, cancellationToken).ConfigureAwait(false) is { } published)
            {
                looks[playlist.Id] = new PlaylistLook(published.Contents.Select(c => c.MediaId).OfType<Guid>().Cast<Guid?>().FirstOrDefault(), published.Contents.Count);
            }
        }

        return new ConnectOptions(proposed, looks);
    }

    /// <summary>The company has as many screens as its offer allows (facturation.md, rule 2).</summary>
    public async Task<bool> FullAsync(CancellationToken cancellationToken = default)
    {
        var limits = await plans.CurrentAsync(cancellationToken).ConfigureAwait(false);
        return limits.Screens is not null && PlanLimits.Full(limits.Screens, await db.Screens.CountAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<(ScreenOutcome Outcome, Guid ScreenId)> ConnectAsync(
        string? code, string? name, Guid zoneId, Guid? playlistId, ScreenShape? shape = null, CancellationToken cancellationToken = default)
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

        if (await FullAsync(cancellationToken).ConfigureAwait(false))
        {
            return (ScreenOutcome.PlanScreens, Guid.Empty);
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
            Orientation = (shape ?? ScreenShape.Landscape).Orientation,
            Rotation = (shape ?? ScreenShape.Landscape).Rotation,
            PublishedOrientation = (shape ?? ScreenShape.Landscape).Orientation,
            PublishedRotation = (shape ?? ScreenShape.Landscape).Rotation,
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

    /// <summary>
    /// « Remplacer l'appareil » (rules 10 bis to 10 quater): the device that shows the code takes the place of the screen's own, which is
    /// disconnected at once. The screen keeps everything else, and the new device shows its published version without « Publier ».
    /// </summary>
    public async Task<ScreenOutcome> ReplaceAsync(Guid screenId, string? code, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (attempts.IsBlocked(access.AccountId))
        {
            return ScreenOutcome.TooManyCodes;
        }

        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.SingleOrDefaultAsync(s => s.Id == screenId, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return ScreenOutcome.NotFound;
        }

        var now = clock.GetUtcNow();
        var typed = ScreenTokens.Normalize(code);
        var request = typed is null ? null
            : await db.PairingRequests.SingleOrDefaultAsync(r => r.Code == typed && r.ExpiresAt > now, cancellationToken).ConfigureAwait(false);
        if (request is null)
        {
            return Refuse();
        }

        (screen.TokenHash, screen.PairedAt, screen.PairedBy) = (request.SecretHash, now, access.AccountId);
        db.PairingRequests.Remove(request);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is DbUpdateConcurrencyException
            || error is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } })
        {
            db.ChangeTracker.Clear();
            return ScreenOutcome.CodeInvalid;
        }

        await db.Contacts.Where(c => c.ScreenId == screenId).ExecuteUpdateAsync(
            set => set.SetProperty(c => c.LastSeenAt, (DateTimeOffset?)null)
                .SetProperty(c => c.PlayerType, (string?)null)
                .SetProperty(c => c.PlayerVersion, (string?)null)
                .SetProperty(c => c.ConfirmedRevision, (string?)null),
            cancellationToken).ConfigureAwait(false);
        signals.Close(screenId);
        await journal.RecordAsync(new Activity(ActivityKind.ScreenDeviceReplaced, screen.Name, screen.Id, Zones: [screen.ZoneId]), cancellationToken).ConfigureAwait(false);
        return ScreenOutcome.Done;
    }

    private ScreenOutcome Refuse() => attempts.Refuse(access.AccountId) ? ScreenOutcome.TooManyCodes : ScreenOutcome.CodeInvalid;
}

/// <summary>
/// The code at its 6th digit (rule 3): <paramref name="Found"/>, or refused; <paramref name="TooMany"/> after 10 refusals.
/// <paramref name="Device"/>, <paramref name="Width"/> and <paramref name="Height"/> are what the device said about itself, if anything.
/// </summary>
public sealed record CodeCheck(bool Found, bool TooMany, string? Device, int? Width, int? Height)
{
    public static readonly CodeCheck Refused = new(false, false, null, null, null);

    public static readonly CodeCheck Stopped = new(false, true, null, null, null);

    /// <summary>True when the picture is taller than wide (rule 3 bis), null when the device gave no size.</summary>
    public bool? Portrait => Width is { } width && Height is { } height ? height > width : null;
}

/// <summary>A published playlist in the window: its first image or video, and how many contents it has.</summary>
public sealed record PlaylistLook(Guid? Preview, int Contents);

/// <summary>What « Connecter un écran » proposes: a name by zone, a look by published playlist.</summary>
public sealed record ConnectOptions(IReadOnlyDictionary<Guid, string> Names, IReadOnlyDictionary<Guid, PlaylistLook> Playlists);
