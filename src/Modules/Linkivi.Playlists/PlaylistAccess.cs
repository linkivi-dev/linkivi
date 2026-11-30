using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Playlists;

/// <summary>
/// Every member sees the playlists; the owner, the administrators and the editors change them. An
/// editor publishes only when every screen of the playlist is in their zones (spec listes.md, rule 12).
/// </summary>
internal sealed class PlaylistAccess(ISignedInPerson person)
{
    public bool CanView => person.Organization is not null;

    public bool CanEdit => person.Organization?.Role is MemberRole.Owner or MemberRole.Admin or MemberRole.Editor;

    public Guid AccountId => person.Account?.Id ?? Guid.Empty;

    /// <summary>The first screen outside the person's zones, or null when they may publish to all of them.</summary>
    public PlaylistScreen? OutOfScope(IReadOnlyList<PlaylistScreen> screens)
    {
        if (person.Organization is not { Role: MemberRole.Editor, AllZones: false } editor)
        {
            return null;
        }

        var zones = editor.ZoneIds ?? [];
        return screens.FirstOrDefault(s => !zones.Contains(s.ZoneId));
    }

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
