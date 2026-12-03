using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Screens;

/// <summary>
/// The owner and the administrators see and change every screen; an editor changes the screens of
/// their zones; a viewer only sees those of their zones (spec ecrans.md, « Droits »).
/// </summary>
internal sealed class ScreenAccess(ISignedInPerson person)
{
    public bool CanView => person.Organization is not null;

    public bool CanEdit => person.Organization?.Role is MemberRole.Owner or MemberRole.Admin or MemberRole.Editor;

    /// <summary>The owner and the administrators: they aim schedules at every screen (ecrans.md, rule 40).</summary>
    public bool CanManage => person.Organization?.Role.ManagesOrganization() == true;

    public Guid AccountId => person.Account?.Id ?? Guid.Empty;

    /// <summary>Whether the person sees the screens of this zone.</summary>
    public bool Sees(Guid zoneId) =>
        person.Organization is { } membership
        && (membership.AllZones || membership.Role.ManagesOrganization() || (membership.ZoneIds ?? []).Contains(zoneId));

    public void DemandView()
    {
        if (!CanView)
        {
            throw new UnauthorizedAccessException("Only the members of the organization see its screens.");
        }
    }

    /// <summary>The owner and the administrators set the company's widgets (applications.md, rule 31).</summary>
    public void DemandManage()
    {
        if (!CanManage)
        {
            throw new UnauthorizedAccessException("Only the owner and the administrators set the widgets.");
        }
    }

    public void DemandEdit()
    {
        if (!CanEdit)
        {
            throw new UnauthorizedAccessException("Viewers cannot change the screens.");
        }
    }
}
