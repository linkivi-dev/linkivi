namespace Linkivi.Accounts.Contracts;

/// <summary>Tells the new owner of an organization, in their language (spec organisations.md, rule 15).</summary>
public sealed record OwnershipMail(Guid NewOwnerId, string OrganizationName, string FormerOwnerName);

public interface IOwnershipMailer
{
    Task SendAsync(OwnershipMail mail, CancellationToken cancellationToken = default);
}
