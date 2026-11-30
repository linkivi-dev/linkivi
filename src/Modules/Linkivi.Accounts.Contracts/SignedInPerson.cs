using Linkivi.Organizations.Contracts;

namespace Linkivi.Accounts.Contracts;

/// <summary>The person behind the current request, known once the session is read.</summary>
public interface ISignedInPerson
{
    /// <summary>Null when nobody is signed in.</summary>
    AccountSummary? Account { get; }

    IReadOnlyList<MembershipSummary> Memberships { get; }

    /// <summary>The organization the person works in, when they have chosen one.</summary>
    MembershipSummary? Organization { get; }
}

public sealed record AccountSummary(Guid Id, string DisplayName, string Email, string Language);
