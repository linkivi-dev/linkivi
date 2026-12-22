using System.Security.Cryptography;
using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Linkivi.Google;

/// <summary>
/// The Google account of the organization (connexions.md, « Compte Google », rules 1 to 3; ADR 0043): every member sees it, the owner and the
/// administrators connect and disconnect it.
/// </summary>
internal sealed partial class GoogleAccountService(
    GoogleDbContext db, ISignedInPerson person, IGoogleProvider provider, IAccountDirectory directory, IDataProtectionProvider protection,
    TimeProvider clock, ILogger<GoogleAccountService> logger)
    : IGoogleAccount
{
    private readonly IDataProtector tokens = protection.CreateProtector(GoogleSession.Purpose);

    public async Task<GoogleAccountView?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (person.Organization is null || await db.Accounts.AsNoTracking().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } account)
        {
            return null;
        }

        var by = await directory.FindAsync([account.ConnectedBy], cancellationToken).ConfigureAwait(false);
        var files = await db.Files.CountAsync(f => !f.Gone && !f.Removed, cancellationToken).ConfigureAwait(false);
        return new GoogleAccountView(account.Email, account.ConnectedAt, by.TryGetValue(account.ConnectedBy, out var member) ? member.DisplayName : "", files)
        {
            Lost = account.LostAt is not null,
        };
    }

    /// <summary>
    /// Keeps the account Google gave, in place of any other: another Google account replaces the first, whose access is revoked. False when
    /// another connection of the same company was saved at the same moment (two answers from Google): nothing is changed.
    /// </summary>
    public async Task<bool> SaveAsync(GoogleGrant grant, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(grant);
        DemandManage();
        var account = await db.Accounts.SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var (previous, before) = (account?.RefreshToken, account?.Subject);
        if (account is null)
        {
            account = new GoogleAccount();
            db.Accounts.Add(account);
        }

        if (account.Subject.Length > 0 && account.Subject != grant.Subject)
        {
            await AskAgainAsync(cancellationToken).ConfigureAwait(false);
        }

        account.Subject = Cut(grant.Subject, GoogleAccount.IdMaxLength);
        account.Email = Cut(grant.Email, GoogleAccount.EmailMaxLength);
        account.RefreshToken = tokens.Protect(grant.RefreshToken);
        account.ConnectedAt = clock.GetUtcNow();
        account.ConnectedBy = person.Account!.Id;
        account.LostAt = null;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            return false;
        }

        // The tables an account to reconnect left without news are read again at once.
        await db.Tables.Where(t => t.Problem == SheetProblem.Account)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Problem, SheetProblem.None).SetProperty(t => t.AttemptedAt, DateTimeOffset.UnixEpoch), cancellationToken).ConfigureAwait(false);
        if (previous is not null && before is not null && before != account.Subject)
        {
            await RevokeAsync(previous, before, cancellationToken).ConfigureAwait(false);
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
        await RevokeAsync(account.RefreshToken, account.Subject, cancellationToken).ConfigureAwait(false);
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
            preference = new GooglePreference();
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

    /// <summary>Another account does not read the files of the one before: each is asked again to Google at the next page that shows it.</summary>
    private Task<int> AskAgainAsync(CancellationToken cancellationToken) =>
        db.Files.ExecuteUpdateAsync(f => f.SetProperty(x => x.CheckedAt, DateTimeOffset.UnixEpoch), cancellationToken);

    /// <summary>
    /// Asks Google to forget an access Linkivi no longer keeps; a failure only leaves a line in the log. Google forgets every access of that
    /// Google account at once, so nothing is asked while another company uses the same one.
    /// </summary>
    private async Task RevokeAsync(string protectedToken, string subject, CancellationToken cancellationToken)
    {
        if (await db.Accounts.IgnoreQueryFilters().AnyAsync(a => a.Subject == subject, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await provider.RevokeAsync(tokens.Unprotect(protectedToken), cancellationToken).ConfigureAwait(false);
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
            throw new UnauthorizedAccessException("Only the owner and the administrators connect or disconnect the Google account.");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google did not revoke the access of a disconnected account.")]
    private static partial void LogRevokeFailed(ILogger logger, Exception exception);
}
