using System.Security.Cryptography;
using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Linkivi.Integrations.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Linkivi.Canva;

/// <summary>
/// The Canva account of the organization (connexions.md, « Compte Canva », rules 1 to 3; ADR 0034): every member sees it, the owner and the
/// administrators connect and disconnect it.
/// </summary>
internal sealed partial class CanvaAccountService(
    CanvaDbContext db, ISignedInPerson person, ICanvaProvider provider, IIntegrations integrations, IDataProtectionProvider protection, TimeProvider clock, ILogger<CanvaAccountService> logger)
    : ICanvaAccount
{
    private readonly IDataProtector tokens = protection.CreateProtector("Linkivi.Canva.RefreshToken");

    public async Task<CanvaAccountView?> GetAsync(CancellationToken cancellationToken = default) =>
        person.Organization is null
            ? null
            : await db.Accounts.AsNoTracking().Select(a => new CanvaAccountView(a.DisplayName, a.ConnectedAt) { Lost = a.LostAt != null }).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Keeps the account Canva gave, in place of any other: a second connection replaces the first, whose access is revoked. False when
    /// another connection of the same company was saved at the same moment (two answers from Canva): nothing is changed.
    /// </summary>
    public async Task<bool> SaveAsync(CanvaGrant grant, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(grant);
        DemandManage();
        var account = await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var previous = account?.RefreshToken;
        if (account is null)
        {
            account = new CanvaAccount();
            db.Accounts.Add(account);
        }

        account.UserId = Cut(grant.UserId, CanvaAccount.IdMaxLength);
        account.TeamId = Cut(grant.TeamId, CanvaAccount.IdMaxLength);
        account.DisplayName = Cut(grant.DisplayName, CanvaAccount.NameMaxLength);
        account.RefreshToken = tokens.Protect(grant.RefreshToken);
        account.ConnectedAt = clock.GetUtcNow();
        account.ConnectedBy = person.Account!.Id;
        account.LostAt = null;
        account.ReadsFolders = grant.ReadsFolders;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            return false;
        }

        if (previous is not null)
        {
            await RevokeAsync(previous, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        DemandManage();
        if (await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } account)
        {
            return;
        }

        db.Accounts.Remove(account);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await RevokeAsync(account.RefreshToken, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> AutoUpdateAsync(CancellationToken cancellationToken = default) =>
        person.Organization is not null
        && await db.Preferences.AsNoTracking().Select(p => (bool?)p.AutoUpdate).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) != false;

    public async Task SetAutoUpdateAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        DemandManage();
        var preference = await db.Preferences.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (preference is null)
        {
            preference = new CanvaPreference();
            db.Preferences.Add(preference);
        }

        preference.AutoUpdate = enabled;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Asks Canva to forget an access Linkivi no longer keeps; a failure only leaves a line in the log, and nothing is asked while Canva
    /// is unplugged in the console.
    /// </summary>
    private async Task RevokeAsync(string protectedToken, CancellationToken cancellationToken)
    {
        if (await integrations.GetAsync(IIntegrations.Canva, cancellationToken).ConfigureAwait(false) is not { } credentials)
        {
            LogRevokeSkipped(logger);
            return;
        }

        try
        {
            await provider.RevokeAsync(credentials, tokens.Unprotect(protectedToken), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or CryptographicException)
        {
            LogRevokeFailed(logger, e);
        }
    }

    private static string Cut(string text, int length) => text.Length > length ? text[..length] : text;

    private void DemandManage()
    {
        if (person.Organization?.CanManage != true || person.Account is null)
        {
            throw new UnauthorizedAccessException("Only the owner and the administrators connect or disconnect the Canva account.");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Canva is unplugged in the console: the access of a disconnected account was not revoked.")]
    private static partial void LogRevokeSkipped(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Canva did not revoke the access of a disconnected account.")]
    private static partial void LogRevokeFailed(ILogger logger, Exception exception);
}
