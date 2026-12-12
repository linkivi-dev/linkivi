using Linkivi.Organizations.Contracts;

namespace Linkivi.Accounts.Contracts;

/// <summary>The person behind the current request, known once the session is read.</summary>
public interface ISignedInPerson
{
    /// <summary>Null when nobody is signed in.</summary>
    AccountSummary? Account { get; }

    /// <summary>The person's organization, when an administrator has deactivated them there.</summary>
    MembershipSummary? Suspended { get; }

    /// <summary>The organization the person works in; null when they belong to none or are deactivated.</summary>
    MembershipSummary? Organization { get; }
}

/// <summary>Theme is « system », « light » or « dark » (charte « Thème »). The super-administrator is the Linkivi team (administration.md).</summary>
public sealed record AccountSummary(Guid Id, string DisplayName, string Email, string Language, string Theme = "system", bool IsSuperAdmin = false);
