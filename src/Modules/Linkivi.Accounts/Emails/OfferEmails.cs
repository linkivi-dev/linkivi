using System.Globalization;
using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Linkivi.Notifications.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;

namespace Linkivi.Accounts.Emails;

/// <summary>
/// The welcome and the reminders of the trial and of the payments (comptes.md, rule 27; facturation.md, rules 17 and 18), written in the
/// owner's language, dates in the organization's time zone. Never counted in the allowance of <see cref="AccountEmails"/>: only the server sends them.
/// </summary>
public sealed class OfferEmails(IStringLocalizer<OfferEmails> text, IEmailSender sender, AccountLinks links, IConfiguration configuration)
{
    /// <summary>The address people write to for help: <c>Platform:ContactEmail</c>, else the super-admin's, as « Contacter Linkivi ».</summary>
    private string? Contact => configuration["Platform:ContactEmail"] is { Length: > 0 } contact ? contact : configuration["Platform:SuperAdmin:Email"];

    public Task SendWelcomeAsync(Account account, WelcomeMail mail, CancellationToken cancellationToken) =>
        SendAsync(account, culture =>
        {
            var offer = mail.FreeEndsAt is { } end
                ? Format(culture, "WelcomeTrial", Day(end, mail.TimeZone, culture))
                : Format(culture, "WelcomePlan", text["Plan_" + mail.Plan]);
            var contact = Contact is { } address ? Format(culture, "ContactLine", address) : "";
            return (
                Format(culture, "WelcomeSubject", mail.OrganizationName),
                Format(
                    culture, "WelcomeBody", account.DisplayName, links.Page("/"), mail.OrganizationName, offer, links.Page("/media"),
                    links.Page("/playlists"), links.Page("/screens"), links.Page("/player"), links.Page("/settings/players"), contact));
        }, cancellationToken);

    public Task SendTrialEndingAsync(Account account, TrialEndingReminder reminder, CancellationToken cancellationToken) =>
        SendAsync(account, culture =>
        {
            var day = Day(reminder.EndsAt, reminder.TimeZone, culture);
            var time = Local(reminder.EndsAt, reminder.TimeZone).ToString("t", culture);
            return (
                Format(culture, "TrialSubject", day),
                Format(culture, "TrialBody", account.DisplayName, links.Page("/organization/offer"), reminder.OrganizationName, day, time));
        }, cancellationToken);

    public Task SendRenewalReminderAsync(Account account, RenewalReminder reminder, CancellationToken cancellationToken) =>
        SendAsync(account, culture =>
        {
            var day = Day(reminder.ChargedAt, reminder.TimeZone, culture);
            var screens = Format(culture, reminder.Screens == 1 ? "ScreensOne" : "ScreensMany", reminder.Screens)
                + (reminder.StorageGigabytes > 0 ? Format(culture, "StorageLine", reminder.StorageGigabytes) : "");
            var card = reminder.Card is { } used ? Format(culture, "CardLine", used) : "";
            return (
                Format(culture, reminder.FirstPayment ? "FirstPaymentSubject" : "RenewalSubject", day),
                Format(
                    culture, "RenewalBody", account.DisplayName, links.Page("/organization/offer"), reminder.OrganizationName, day,
                    text["Plan_" + reminder.Plan], text[reminder.Yearly ? "PaidYearly" : "PaidMonthly"],
                    reminder.Amount.ToString("N2", culture), reminder.AmountWithVat.ToString("N2", culture), screens, card));
        }, cancellationToken);

    private async Task SendAsync(Account account, Func<CultureInfo, (string Subject, string Body)> write, CancellationToken cancellationToken)
    {
        var previous = CultureInfo.CurrentUICulture;
        var culture = CultureInfo.GetCultureInfo(account.Language);
        CultureInfo.CurrentUICulture = culture;
        EmailMessage message;
        try
        {
            var (subject, body) = write(culture);
            message = new EmailMessage(account.Email!, subject, body);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }

        await sender.SendAsync(message, cancellationToken).ConfigureAwait(false);
    }

    private string Format(CultureInfo culture, string key, params object[] values) => string.Format(culture, text[key], values);

    private static string Day(DateTimeOffset moment, string timeZone, CultureInfo culture) => Local(moment, timeZone).ToString("D", culture);

    private static DateTimeOffset Local(DateTimeOffset moment, string timeZone) =>
        TimeZoneInfo.ConvertTime(moment, TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone) ? zone : TimeZoneInfo.Utc);
}
