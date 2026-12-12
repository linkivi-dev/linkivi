namespace Linkivi.Accounts.Contracts;

/// <summary>A reminder to the owner that the data of their suspended organization will be erased (facturation.md, rule 4).</summary>
public sealed record ErasureReminder(Guid OwnerId, string OrganizationName, DateTimeOffset ErasedAt);

public interface IOfferMailer
{
    Task SendErasureReminderAsync(ErasureReminder reminder, CancellationToken cancellationToken = default);
}
