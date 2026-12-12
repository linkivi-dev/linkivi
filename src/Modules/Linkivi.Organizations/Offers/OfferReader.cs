using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.Configuration;

namespace Linkivi.Organizations.Offers;

/// <summary>What Réglages › Offre shows (facturation.md, rule 4 ter): the offer, the owner to contact, the Linkivi address.</summary>
public sealed record OfferView(OfferStatus Offer, bool IsOwner, string? OwnerName, string? OwnerEmail, string? ContactEmail, string OrganizationName, TimeZoneInfo Zone);

internal sealed class OfferReader(
    IOffers offers, ISignedInPerson person, IOrganizationDirectory organizations, IAccountDirectory accounts, IConfiguration configuration)
{
    /// <summary>The address « Contacter Linkivi » writes to: <c>Platform:ContactEmail</c>, else the super-admin's.</summary>
    public string? ContactEmail => configuration["Platform:ContactEmail"] is { Length: > 0 } contact ? contact : configuration["Platform:SuperAdmin:Email"];

    public async Task<OfferView?> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (person.Organization is not { } membership
            || await offers.CurrentAsync(cancellationToken).ConfigureAwait(false) is not { } offer
            || await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false) is not { } organization)
        {
            return null;
        }

        string? ownerName = null, ownerEmail = null;
        if (membership.Role != MemberRole.Owner
            && await organizations.OwnerAsync(membership.OrganizationId, cancellationToken).ConfigureAwait(false) is { } ownerId
            && (await accounts.FindAsync([ownerId], cancellationToken).ConfigureAwait(false)).GetValueOrDefault(ownerId) is { } owner)
        {
            (ownerName, ownerEmail) = (owner.DisplayName, owner.Email);
        }

        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(organization.TimeZone, out var found) ? found : TimeZoneInfo.Utc;
        return new OfferView(offer, membership.Role == MemberRole.Owner, ownerName, ownerEmail, ContactEmail, organization.Name, zone);
    }
}
