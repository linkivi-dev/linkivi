using System.Globalization;
using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts.Emails;

/// <summary>Finds the owner's account for the e-mails about the offer; an owner deleted meanwhile gets nothing.</summary>
internal sealed class OfferMailer(UserManager<Account> users, AccountEmails emails, OfferEmails offers, AccountLinks links) : IOfferMailer
{
    public async Task SendErasureReminderAsync(ErasureReminder reminder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (await OwnerAsync(reminder.OwnerId).ConfigureAwait(false) is { } account)
        {
            var zone = TimeZoneInfo.TryFindSystemTimeZoneById(reminder.TimeZone, out var found) ? found : TimeZoneInfo.Utc;
            var day = TimeZoneInfo.ConvertTime(reminder.ErasedAt, zone).ToString("D", CultureInfo.GetCultureInfo(account.Language));
            await emails.SendErasureReminderAsync(account, reminder.OrganizationName, day, links.Page("/organization/offer"), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    public async Task SendWelcomeAsync(WelcomeMail mail, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mail);
        if (await OwnerAsync(mail.OwnerId).ConfigureAwait(false) is { } account)
        {
            await offers.SendWelcomeAsync(account, mail, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task SendTrialEndingAsync(TrialEndingReminder reminder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (await OwnerAsync(reminder.OwnerId).ConfigureAwait(false) is { } account)
        {
            await offers.SendTrialEndingAsync(account, reminder, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task SendRenewalReminderAsync(RenewalReminder reminder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (await OwnerAsync(reminder.OwnerId).ConfigureAwait(false) is { } account)
        {
            await offers.SendRenewalReminderAsync(account, reminder, cancellationToken).ConfigureAwait(false);
        }
    }

    private Task<Account?> OwnerAsync(Guid id) => users.FindByIdAsync(id.ToString());
}
