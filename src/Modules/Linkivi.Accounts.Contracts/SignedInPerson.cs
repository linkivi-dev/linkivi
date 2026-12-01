using Linkivi.Organizations.Contracts;

namespace Linkivi.Accounts.Contracts;

/// <summary>The person behind the current request, known once the session is read.</summary>
public interface ISignedInPerson
{
    /// <summary>Null when nobody is signed in.</summary>
    AccountSummary? Account { get; }

    /// <summary>The organizations the person can work in: active memberships only.</summary>
    IReadOnlyList<MembershipSummary> Memberships { get; }

    /// <summary>The organization chosen last, when an administrator has since deactivated the person there.</summary>
    MembershipSummary? Suspended { get; }

    /// <summary>The organization the person works in, when they have chosen one.</summary>
    MembershipSummary? Organization { get; }
}

/// <summary>Theme is « system », « light » or « dark » (charte « Thème »).</summary>
public sealed record AccountSummary(Guid Id, string DisplayName, string Email, string Language, string Theme = "system");
