using System.Runtime.CompilerServices;
using System.Globalization;
using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Linkivi.Notifications.Contracts;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;

namespace Linkivi.Accounts.Emails;

/// <summary>
/// The e-mails of the account journeys, written in the account's language. An address gets at
/// most <see cref="MaxPerAddress"/> of them per quarter of an hour, so that nobody can flood a
/// mailbox from the sign-in pages.
/// </summary>
public sealed class AccountEmails(IStringLocalizer<AccountEmails> text, IEmailSender sender, IMemoryCache cache)
{
    public const int MaxPerAddress = 3;

    public Task SendVerificationAsync(Account account, Uri link, CancellationToken cancellationToken) =>
        SendAsync(account, "VerifySubject", "VerifyBody", link, cancellationToken);

    public Task SendPasswordResetAsync(Account account, Uri link, CancellationToken cancellationToken) =>
        SendAsync(account, "ResetSubject", "ResetBody", link, cancellationToken);

    /// <summary>Written in the inviter's current language: the invited person has no account yet.</summary>
    /// <returns>False when the address already got its share of e-mails: nothing is sent.</returns>
    public async Task<bool> SendInvitationAsync(InvitationMail mail, Uri link, CancellationToken cancellationToken)
    {
        if (!TakeAllowance(mail.To))
        {
            return false;
        }

        var message = new EmailMessage(
            mail.To,
            string.Format(CultureInfo.CurrentCulture, text["InvitationSubject"], mail.OrganizationName),
            string.Format(
                CultureInfo.CurrentCulture, text["InvitationBody"], mail.InviterName, mail.OrganizationName,
                text["Role_" + mail.Role], mail.ExpiresAt.ToString("d", CultureInfo.CurrentCulture), link));
        await sender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Not counted in the allowance: only an owner who typed their password can cause it.</summary>
    public Task SendOwnershipAsync(Account account, OwnershipMail mail, Uri link, CancellationToken cancellationToken) =>
        SendAsync(account, "OwnershipSubject", "OwnershipBody", link, cancellationToken, limited: false, mail.OrganizationName, mail.FormerOwnerName);

    /// <summary>Not counted in the allowance: the server sends it, at most twice per organization.</summary>
    public Task SendErasureReminderAsync(Account account, string organizationName, string day, Uri link, CancellationToken cancellationToken) =>
        SendAsync(account, "ErasureSubject", "ErasureBody", link, cancellationToken, limited: false, organizationName, day);

    /// <summary>The body's placeholders are the person's name, the link, then <paramref name="more"/>.</summary>
    private async Task SendAsync(
        Account account, string subjectKey, string bodyKey, Uri link, CancellationToken cancellationToken, bool limited = true, params string[] more)
    {
        if (limited && !TakeAllowance(account.Email!))
        {
            return;
        }

        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(account.Language);
        try
        {
            var message = new EmailMessage(
                account.Email!,
                string.Format(CultureInfo.CurrentCulture, text[subjectKey], more),
                string.Format(CultureInfo.CurrentCulture, text[bodyKey], [account.DisplayName, link, .. more]));
            await sender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    private bool TakeAllowance(string address)
    {
        var sent = cache.GetOrCreate("account-mails:" + address.ToUpperInvariant(), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15);
            return new StrongBox<int>();
        })!;
        return Interlocked.Increment(ref sent.Value) <= MaxPerAddress;
    }
}
