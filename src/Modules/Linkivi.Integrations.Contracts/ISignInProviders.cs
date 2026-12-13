namespace Linkivi.Integrations.Contracts;

/// <summary>
/// « Se connecter avec … » (comptes.md, rules 19 to 26; ADR 0035): the providers plugged with « Connexion » on, and the exchanges with them.
/// The Accounts module keeps the state, the nonce and the PKCE verifier; this module knows how each provider talks.
/// </summary>
public interface ISignInProviders
{
    /// <summary>
    /// Every provider one can sign in with, in the fixed order of the buttons: Microsoft, Google, Apple, then the others by name
    /// (administration.md, rule 17). <see cref="SignInProvider.IsOn"/>: plugged with « Connexion » on, so its button is shown.
    /// </summary>
    Task<IReadOnlyList<SignInProvider>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Where the browser goes to sign in at the provider; null when it is not plugged with « Connexion » on.</summary>
    Task<string?> StartAsync(string key, SignInStart start, CancellationToken cancellationToken = default);

    /// <summary>The person the provider vouches for, once the code is exchanged and the identity checked; null when anything fails.</summary>
    Task<ProviderIdentity?> FinishAsync(string key, SignInAnswer answer, CancellationToken cancellationToken = default);

    /// <summary>
    /// The team's test sign-in with a provider added in the console (administration.md, rule 17): what it read, or null when it failed. Only
    /// the Linkivi team may call it; the console shows the result at <see cref="TestPage"/>.
    /// </summary>
    Task RecordTestAsync(string key, ProviderIdentity? identity, CancellationToken cancellationToken = default);

    /// <summary>The window of the console where the team sees the result of its test sign-in.</summary>
    static string TestPage(string key) => $"/console/integrations?add={Uri.EscapeDataString(key)}";
}

/// <summary>A provider one can sign in with; its button is shown only when <paramref name="IsOn"/>.</summary>
public sealed record SignInProvider(string Key, string Name, bool IsOn);

/// <summary>
/// What goes to the provider: the return address, the state, the nonce the identity token must carry, and the PKCE challenge (S256). <paramref name="Test"/>: the team's test
/// sign-in, which may use a provider not added yet (a draft).
/// </summary>
public sealed record SignInStart(string Callback, string State, string Nonce, string Challenge, bool Test = false);

/// <summary>
/// What came back: the code, with the return address, the nonce and the verifier given at the start. <paramref name="User"/> is the
/// « user » field Apple posts at the first authorization, with the person's name. <paramref name="Test"/>: the answer of a test sign-in.
/// </summary>
public sealed record SignInAnswer(string Code, string Callback, string Nonce, string Verifier, string? User = null, bool Test = false);

/// <summary>
/// The person at the provider: <paramref name="Subject"/> is their stable id there. <paramref name="EmailVerified"/> is true only when the
/// provider guarantees the address (comptes.md, rule 21).
/// </summary>
public sealed record ProviderIdentity(string Key, string Subject, string? Email, bool EmailVerified, string? Name);
