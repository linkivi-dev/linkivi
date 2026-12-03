using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Screens.Player;

/// <summary>Codes asked for by devices not yet paired (spec ecrans.md, rule 1; ADR 0010).</summary>
internal sealed class PairingService(ScreensDbContext db, TimeProvider clock)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(30);

    /// <summary>A code no other pending request has; expired requests are deleted first.</summary>
    public async Task<PairingCode> CreateAsync(PairingDevice? device = null, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var (type, width, height) = device?.Kept() ?? (null, null, null);
        await db.PairingRequests.Where(r => r.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        for (var attempt = 1; ; attempt++)
        {
            var secret = ScreenTokens.NewSecret();
            var request = new PairingRequest
            {
                Id = Guid.CreateVersion7(),
                Code = ScreenTokens.NewCode(),
                SecretHash = ScreenTokens.Hash(secret),
                CreatedAt = now,
                ExpiresAt = now + CodeLifetime,
                Device = type,
                Width = width,
                Height = height,
            };
            db.PairingRequests.Add(request);
            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return new PairingCode(request.Code, request.ExpiresAt, secret);
            }
            catch (DbUpdateException error) when (attempt < 5 && error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>Waiting, paired, or null when the request expired or never existed (the device asks for a new code).</summary>
    public async Task<PairingStatus?> StatusAsync(string secret, CancellationToken cancellationToken = default)
    {
        var hash = ScreenTokens.Hash(secret);
        var now = clock.GetUtcNow();
        if (await db.PairingRequests.AnyAsync(r => r.SecretHash == hash && r.ExpiresAt > now, cancellationToken).ConfigureAwait(false))
        {
            return new PairingStatus(Paired: false);
        }

        return await db.Screens.IgnoreQueryFilters().AnyAsync(s => s.TokenHash == hash, cancellationToken).ConfigureAwait(false)
            ? new PairingStatus(Paired: true)
            : null;
    }
}
