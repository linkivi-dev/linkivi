using System.Globalization;
using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts.Emails;

internal sealed class OfferMailer(UserManager<Account> users, AccountEmails emails, AccountLinks links) : IOfferMailer
{
    public async Task SendErasureReminderAsync(ErasureReminder reminder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (await users.FindByIdAsync(reminder.OwnerId.ToString()).ConfigureAwait(false) is { } account)
        {
            var zone = TimeZoneInfo.TryFindSystemTimeZoneById(reminder.TimeZone, out var found) ? found : TimeZoneInfo.Utc;
            var day = TimeZoneInfo.ConvertTime(reminder.ErasedAt, zone).ToString("D", CultureInfo.GetCultureInfo(account.Language));
            await emails.SendErasureReminderAsync(account, reminder.OrganizationName, day, links.Page("/organization/offer"), cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
