using System.Collections.Concurrent;
using System.Security.Cryptography;
using Linkivi.Canva.Contracts;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Linkivi.Canva;

/// <summary>
/// The access tokens of the companies, kept in memory only until shortly before they expire (ADR 0034 and 0036). One refresh at a time per
/// company: Canva takes a refresh token once.
/// </summary>
internal sealed class CanvaTokenCache
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> locks = new();
    private readonly ConcurrentDictionary<Guid, (string Access, string For, DateTimeOffset Until)> tokens = new();

    public SemaphoreSlim LockOf(Guid organization) => locks.GetOrAdd(organization, _ => new SemaphoreSlim(1, 1));

    /// <summary>The access token kept for this refresh token, while it is valid.</summary>
    public string? Get(Guid organization, string protectedRefresh, DateTimeOffset now) =>
        tokens.TryGetValue(organization, out var kept) && kept.For == protectedRefresh && kept.Until > now ? kept.Access : null;

    public void Keep(Guid organization, string access, string protectedRefresh, DateTimeOffset until) => tokens[organization] = (access, protectedRefresh, until);

    public void Forget(Guid organization) => tokens.TryRemove(organization, out _);
}

/// <summary>
/// An access token for the Canva account of the current organization: the one kept, or a new one asked with the refresh token, whose
/// replacement is saved at once. Canva refusing the refresh token marks the account « à reconnecter » (ADR 0036).
/// </summary>
internal sealed partial class CanvaSession(
    CanvaDbContext db, ICanvaDesignSource source, CanvaTokenCache cache, IDataProtectionProvider protection, IIntegrations integrations, TimeProvider clock,
    ILogger<CanvaSession> logger)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Linkivi.Canva.RefreshToken");

    public async Task<(CanvaReach Reach, string? Access)> AccessAsync(CancellationToken cancellationToken)
    {
        if (await db.Accounts.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } known)
        {
            return (CanvaReach.NoAccount, null);
        }

        var gate = cache.LockOf(known.OrganizationId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var account = await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (account is null)
            {
                return (CanvaReach.NoAccount, null);
            }

            await db.Entry(account).ReloadAsync(cancellationToken).ConfigureAwait(false);

            if (account.LostAt is not null)
            {
                return (CanvaReach.Lost, null);
            }

            var now = clock.GetUtcNow();
            if (cache.Get(account.OrganizationId, account.RefreshToken, now) is { } kept)
            {
                return (CanvaReach.Ready, kept);
            }

            CanvaTokens? fresh;
            try
            {
                if (await integrations.GetAsync(IIntegrations.Canva, cancellationToken).ConfigureAwait(false) is not { } credentials)
                {
                    return (CanvaReach.Down, null);
                }

                fresh = await source.RefreshAsync(credentials, tokens.Unprotect(account.RefreshToken), cancellationToken).ConfigureAwait(false);
            }
            catch (CryptographicException)
            {
                fresh = null;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                LogDown(logger, e);
                return (CanvaReach.Down, null);
            }

            if (fresh is null)
            {
                account.LostAt = now;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                cache.Forget(account.OrganizationId);
                return (CanvaReach.Lost, null);
            }

            account.RefreshToken = tokens.Protect(fresh.Refresh);
            await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            cache.Keep(account.OrganizationId, fresh.Access, account.RefreshToken, now + fresh.Life - TimeSpan.FromMinutes(5));
            return (CanvaReach.Ready, fresh.Access);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Canva no longer takes the access token kept: the next call asks for another.</summary>
    public async Task ForgetAsync(CancellationToken cancellationToken)
    {
        if (await db.Accounts.AsNoTracking().Select(a => (Guid?)a.OrganizationId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } organization)
        {
            cache.Forget(organization);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Canva did not answer the refresh of an access token.")]
    private static partial void LogDown(ILogger logger, Exception exception);
}
