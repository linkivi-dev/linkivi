namespace Linkivi.Accounts.Contracts;

/// <summary>
/// Who may open a page. Without an explicit policy, a page needs a signed-in member of the
/// current organization.
/// </summary>
public static class AccessPolicies
{
    /// <summary>Signed in, with or without an organization chosen (account and organization pages).</summary>
    public const string SignedIn = "signed-in";

    /// <summary>The Linkivi team, on the platform's console (administration.md).</summary>
    public const string Platform = "platform";
}
