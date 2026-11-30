using System.Globalization;
using Linkivi.Accounts.Data;
using Linkivi.Notifications.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Accounts.Emails;

/// <summary>The e-mails of the account journeys, written in the account's language.</summary>
public sealed class AccountEmails(IStringLocalizer<AccountEmails> text, IEmailSender sender)
{
    public Task SendVerificationAsync(Account account, Uri link, CancellationToken cancellationToken) =>
        SendAsync(account, "VerifySubject", "VerifyBody", link, cancellationToken);

    public Task SendPasswordResetAsync(Account account, Uri link, CancellationToken cancellationToken) =>
        SendAsync(account, "ResetSubject", "ResetBody", link, cancellationToken);

    private async Task SendAsync(Account account, string subjectKey, string bodyKey, Uri link, CancellationToken cancellationToken)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(account.Language);
        try
        {
            var message = new EmailMessage(
                account.Email!,
                text[subjectKey],
                string.Format(CultureInfo.CurrentCulture, text[bodyKey], account.DisplayName, link));
            await sender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
