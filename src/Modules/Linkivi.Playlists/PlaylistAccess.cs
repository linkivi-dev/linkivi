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

    public void DemandView()
    {
        if (!CanView)
        {
            throw new UnauthorizedAccessException("Only the members of the organization see its playlists.");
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
