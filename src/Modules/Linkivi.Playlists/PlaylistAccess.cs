using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Playlists;

/// <summary>
/// Every member sees the playlists; the owner, the administrators and the editors change them.
/// </summary>
internal sealed class PlaylistAccess(ISignedInPerson person)
{
    public bool CanView => person.Organization is not null;

    public bool CanEdit => person.Organization?.Role is MemberRole.Owner or MemberRole.Admin or MemberRole.Editor;

    public Guid AccountId => person.Account?.Id ?? Guid.Empty;

    /// <summary>The owner and the administrators turn the organization's applications on or off (applications.md, rule 16).</summary>
    public bool CanManage => person.Organization?.Role.ManagesOrganization() == true;

    /// <summary>Whether the person sees the screens of this zone by name (listes.md, rule 17; ecrans.md, « Droits »).</summary>
    public bool Sees(Guid zoneId) =>
        person.Organization is { } membership
        && (membership.AllZones || membership.Role.ManagesOrganization() || (membership.ZoneIds ?? []).Contains(zoneId));

    public void DemandView()
    {
        if (!CanView)
        {
            throw new UnauthorizedAccessException("Only the members of the organization see its playlists.");
        }
    }

    public void DemandManage()
    {
        if (!CanManage)
        {
            throw new UnauthorizedAccessException("Only the owner and the administrators turn applications on or off.");
        }
    }

    public void DemandEdit()
    {
        if (!CanEdit)
        {
            throw new UnauthorizedAccessException("Viewers cannot change the playlists.");
        }
    }
}
