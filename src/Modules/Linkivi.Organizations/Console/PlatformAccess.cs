using Linkivi.Accounts.Contracts;

namespace Linkivi.Organizations.Console;

/// <summary>The console reads and changes every client: only the Linkivi team may (administration.md, « Droits »), whatever the page did.</summary>
internal sealed class PlatformAccess(ISignedInPerson person)
{
    public Guid TeamMember => person.Account is { IsSuperAdmin: true } account ? account.Id : throw new UnauthorizedAccessException();

    public void Demand() => _ = TeamMember;
}
