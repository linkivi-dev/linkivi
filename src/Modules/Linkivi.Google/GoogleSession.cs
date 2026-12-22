using System.Collections.Concurrent;
using System.Security.Cryptography;
using Linkivi.Google.Contracts;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Linkivi.Google;

/// <summary>
/// The access tokens of the companies, kept in memory only until shortly before they expire (ADR 0043). One refresh at a time per
/// company.
/// </summary>
internal sealed class GoogleTokenCache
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
/// An access token for the Google account of the current organization: the one kept, or a new one asked with the refresh token, which
/// is replaced only when Google gives another. Google refusing the refresh token marks the account « à reconnecter » (ADR 0043).
/// </summary>
internal sealed partial class GoogleSession(
    GoogleDbContext db, IGoogleProvider source, GoogleTokenCache cache, IDataProtectionProvider protection, IIntegrations integrations, TimeProvider clock,
    ILogger<GoogleSession> logger)
{
    public const string Purpose = "Linkivi.Google.RefreshToken";

    private readonly IDataProtector tokens = protection.CreateProtector(Purpose);

    public async Task<(GoogleReach Reach, string? Access)> AccessAsync(CancellationToken cancellationToken)
    {
        if (await db.Accounts.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } known)
        {
            return (GoogleReach.NoAccount, null);
        }

        var gate = cache.LockOf(known.OrganizationId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var account = await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (account is null)
            {
                return (GoogleReach.NoAccount, null);
            }

            await db.Entry(account).ReloadAsync(cancellationToken).ConfigureAwait(false);

            if (account.LostAt is not null)
            {
                return (GoogleReach.Lost, null);
            }

            var now = clock.GetUtcNow();
            if (cache.Get(account.OrganizationId, account.RefreshToken, now) is { } kept)
            {
                return (GoogleReach.Ready, kept);
            }

            GoogleTokens? fresh;
            try
            {
                if (await integrations.GetAsync(IIntegrations.Google, cancellationToken).ConfigureAwait(false) is not { } credentials)
                {
                    return (GoogleReach.Down, null);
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
                return (GoogleReach.Down, null);
            }

            if (fresh is null)
            {
                account.LostAt = now;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                cache.Forget(account.OrganizationId);
                return (GoogleReach.Lost, null);
            }

            if (fresh.Refresh is { } replacement)
            {
                account.RefreshToken = tokens.Protect(replacement);
                await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            }

            cache.Keep(account.OrganizationId, fresh.Access, account.RefreshToken, now + fresh.Life - TimeSpan.FromMinutes(5));
            return (GoogleReach.Ready, fresh.Access);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Google no longer takes the access token kept: the next call asks for another.</summary>
    public async Task ForgetAsync(CancellationToken cancellationToken)
    {
        if (await db.Accounts.AsNoTracking().Select(a => (Guid?)a.OrganizationId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } organization)
        {
            cache.Forget(organization);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google did not answer the refresh of an access token.")]
    private static partial void LogDown(ILogger logger, Exception exception);
}
