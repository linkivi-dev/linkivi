using Linkivi.Organizations.Contracts;

namespace Linkivi.Accounts.Contracts;

/// <summary>A reminder to the owner that the data of their suspended organization will be erased (facturation.md, rule 4), dated in its time zone (IANA name).</summary>
public sealed record ErasureReminder(Guid OwnerId, string OrganizationName, DateTimeOffset ErasedAt, string TimeZone);

/// <summary>The welcome of a new organization's owner (comptes.md, rule 27); <paramref name="FreeEndsAt"/> is set during the trial.</summary>
public sealed record WelcomeMail(Guid OwnerId, string OrganizationName, Plan Plan, DateTimeOffset? FreeEndsAt, string TimeZone);

/// <summary>The trial ends soon (facturation.md, rule 17).</summary>
public sealed record TrialEndingReminder(Guid OwnerId, string OrganizationName, DateTimeOffset EndsAt, string TimeZone);

/// <summary>
/// The card will be charged soon (facturation.md, rule 18): the offer and the amount of the coming payment, excluding then including VAT,
/// for <paramref name="Screens"/> screens; <paramref name="Card"/> as « Visa •••• 4242 » when known;
/// <paramref name="StorageGigabytes"/> is the storage in addition to the offer.
/// </summary>
public sealed record RenewalReminder(
    Guid OwnerId, string OrganizationName, Plan Plan, bool Yearly, int Screens, decimal Amount, decimal AmountWithVat,
    DateTimeOffset ChargedAt, bool FirstPayment, string? Card, string TimeZone, int StorageGigabytes = 0);

/// <summary>The e-mails about the offer, written by the Accounts module in the owner's language.</summary>
public interface IOfferMailer
{
    Task SendErasureReminderAsync(ErasureReminder reminder, CancellationToken cancellationToken = default);

    Task SendWelcomeAsync(WelcomeMail mail, CancellationToken cancellationToken = default);

    Task SendTrialEndingAsync(TrialEndingReminder reminder, CancellationToken cancellationToken = default);

    Task SendRenewalReminderAsync(RenewalReminder reminder, CancellationToken cancellationToken = default);
}
