using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations.Management;

/// <summary>Who may manage the current organization: its owner and its administrators (rules 4 and 21).</summary>
internal sealed class OrganizationAccess(ISignedInPerson person)
{
    public bool CanManage => person.Organization?.Role.ManagesOrganization() == true;

    /// <summary>Refuses the work when the page let a request through that it should not have.</summary>
    public void Demand()
    {
        if (!CanManage)
        {
            throw new UnauthorizedAccessException("Only the owner and the administrators manage the organization.");
        }
    }
}
