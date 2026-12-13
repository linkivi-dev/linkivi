namespace Linkivi.Integrations.SignIn;

/// <summary>Where the identity of the person is read after the exchange of the code.</summary>
internal enum IdentitySource
{
    /// <summary>The identity token of OpenID Connect, received directly from the token address.</summary>
    IdToken,

    /// <summary>The OpenID Connect « userinfo » address, with the access token (LinkedIn puts nothing else in its identity token).</summary>
    UserInfo,

    /// <summary>GitHub's « /user », then « /user/emails » for the primary and verified address (ADR 0035).</summary>
    GitHub,

    /// <summary>Facebook's Graph « /me »: the address it gives is not said to be verified.</summary>
    Facebook,

    /// <summary>An added OAuth 2.0 provider: its profile address, read in the fields the team named (administration.md, rule 17).</summary>
    Fields,
}

/// <summary>
/// How a shipped provider is asked for an identity (ADR 0035), from its official documentation (checked on 2026-12-13): authorization
/// address, scopes, where the identity comes from, whether it supports PKCE and the nonce, and the issuers its identity token may carry.
/// <c>{tid}</c> in an issuer stands for the « tid » claim of the token (Microsoft, multi-tenant). <see cref="FormPost"/>: the provider posts
/// its answer to the return address (Apple, when the name and the address are asked). <see cref="Guarded"/>: the addresses were typed in the console,
/// so Linkivi never connects to a private address for them (<see cref="Added.SafeAddress"/>).
/// </summary>
internal sealed record SignInRecipe(
    string Authorize, string Scopes, IdentitySource Source, bool Pkce, bool Nonce, IReadOnlyList<string> Issuers, string? Profile = null,
    bool FormPost = false, IdentityFields? Fields = null, bool Guarded = false)
{
    public static readonly IReadOnlyDictionary<string, SignInRecipe> Shipped = new Dictionary<string, SignInRecipe>
    {
        ["microsoft"] = new("https://login.microsoftonline.com/common/oauth2/v2.0/authorize", "openid email profile", IdentitySource.IdToken,
            Pkce: true, Nonce: true, ["https://login.microsoftonline.com/{tid}/v2.0"]),
        ["google"] = new("https://accounts.google.com/o/oauth2/v2/auth", "openid email profile", IdentitySource.IdToken, Pkce: true, Nonce: true,
            ["https://accounts.google.com", "accounts.google.com"]),
        ["apple"] = new("https://appleid.apple.com/auth/authorize", "name email", IdentitySource.IdToken, Pkce: false, Nonce: true,
            ["https://appleid.apple.com"], FormPost: true),
        ["github"] = new("https://github.com/login/oauth/authorize", "read:user user:email", IdentitySource.GitHub, Pkce: true, Nonce: false, [],
            "https://api.github.com/user"),
        ["gitlab"] = new("https://gitlab.com/oauth/authorize", "openid email profile", IdentitySource.IdToken, Pkce: true, Nonce: true,
            ["https://gitlab.com"]),
        ["linkedin"] = new("https://www.linkedin.com/oauth/v2/authorization", "openid profile email", IdentitySource.UserInfo, Pkce: false,
            Nonce: false, [], "https://api.linkedin.com/v2/userinfo"),
        ["facebook"] = new("https://www.facebook.com/v27.0/dialog/oauth", "email public_profile", IdentitySource.Facebook, Pkce: false,
            Nonce: false, [], "https://graph.facebook.com/v27.0/me?fields=id,name,email"),
        ["slack"] = new("https://slack.com/openid/connect/authorize", "openid email profile", IdentitySource.IdToken, Pkce: false, Nonce: true,
            ["https://slack.com"]),
    };
}

/// <summary>The fields of the profile of an added provider; a dotted name reads inside an object (« data.id »).</summary>
internal sealed record IdentityFields(string Id, string Email, string? Verified, string? Name);

/// <summary>The order of the buttons (administration.md, rule 17): Microsoft, Google, Apple, then the others by name.</summary>
internal static class SignInOrder
{
    private static readonly string[] First = ["microsoft", "google", "apple"];

    public static List<T> Sort<T>(IEnumerable<T> providers, Func<T, string> key, Func<T, string> name) =>
        [.. providers.OrderBy(p => Array.IndexOf(First, key(p)) is var rank and >= 0 ? rank : First.Length)
            .ThenBy(name, StringComparer.OrdinalIgnoreCase)];
}
