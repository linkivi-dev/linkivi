using Linkivi.Integrations.Contracts;

namespace Linkivi.Accounts.Pages;

/// <summary>
/// The buttons under the sign-in form (maquette console-integrations.html, decision 4): up to four providers, a large button each; beyond,
/// Microsoft, Google and Apple keep theirs and the others go in a grid of two columns.
/// </summary>
public static class ProviderButtonLayout
{
    public const int MaxLarge = 4;

    private static readonly string[] AlwaysLarge = ["microsoft", "google", "apple"];

    /// <summary>The providers that are on, in their order, split into large buttons and the grid.</summary>
    public static (IReadOnlyList<SignInProvider> Large, IReadOnlyList<SignInProvider> Grid) Split(IEnumerable<SignInProvider> providers)
    {
        var on = providers.Where(p => p.IsOn).ToList();
        return on.Count <= MaxLarge
            ? (on, [])
            : (on.Where(p => AlwaysLarge.Contains(p.Key)).ToList(), on.Where(p => !AlwaysLarge.Contains(p.Key)).ToList());
    }
}
