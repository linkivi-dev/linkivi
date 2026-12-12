using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations.Management;

/// <summary>
/// Who may manage the current organization: its owner and its administrators (rules 4 and 21). While the organization is
/// suspended they still see everything, and change nothing (facturation.md, rule 4).
/// </summary>
internal sealed class OrganizationAccess(ISignedInPerson person)
{
    public bool CanView => person.Organization?.Role.ManagesOrganization() == true;

    public bool CanManage => person.Organization?.CanManage == true;

    /// <summary>Refuses the work when the page let a request through that it should not have.</summary>
    public void Demand()
    {
        if (!CanManage)
        {
            throw new UnauthorizedAccessException("Only the owner and the administrators manage the organization.");
        }
    }

    /// <summary>Refuses to show what only the owner and the administrators see.</summary>
    public void DemandView()
    {
        if (!CanView)
        {
            throw new UnauthorizedAccessException("Only the owner and the administrators see the organization's settings.");
        }
    }
}
