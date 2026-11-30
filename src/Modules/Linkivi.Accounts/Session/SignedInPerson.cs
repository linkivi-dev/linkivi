using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Accounts.Session;

internal sealed class SignedInPerson : ISignedInPerson
{
    public AccountSummary? Account { get; set; }

    public IReadOnlyList<MembershipSummary> Memberships { get; set; } = [];

    public MembershipSummary? Organization { get; set; }

    public MembershipSummary? Suspended { get; set; }
}
