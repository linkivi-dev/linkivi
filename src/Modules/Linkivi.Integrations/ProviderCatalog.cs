namespace Linkivi.Integrations;

/// <summary>How Linkivi talks to a provider: shown under its name in the console (« Prérempli · OpenID Connect »).</summary>
public enum Protocol
{
    OpenIdConnect,
    OAuth2,

    /// <summary>OpenID Connect with a client secret Linkivi signs itself with the private key (ADR 0035).</summary>
    SignInWithApple,

    /// <summary>Stripe's secret key, for the payment of the offers (ADR 0038): its webhook address stands for the return address.</summary>
    Stripe,
}

/// <summary>How the client id and secret go to the token address.</summary>
public enum TokenAuth
{
    /// <summary>In the posted form (client_secret_post).</summary>
    Form,

    /// <summary>In an « Authorization: Basic » header (client_secret_basic).</summary>
    Basic,

    /// <summary>In the address, with GET (Facebook).</summary>
    Query,
}

/// <summary>
/// A provider shipped with Linkivi (ADR 0035): described here, only its credentials and switches are in the database.
/// <see cref="Applications"/> are the applications of the Store it unlocks (applications.md, rule 98); <paramref name="AppNames"/>
/// names them in the console, also those still to come.
/// </summary>
public sealed record ShippedProvider(
    string Key, string Name, Protocol Protocol, string TokenAddress, bool SignIn, string? AppNames, string Portal, string PortalAddress,
    TokenAuth Auth = TokenAuth.Form, string? CallbackPath = null)
{
    public IReadOnlyList<string> Applications { get; init; } = [];

    /// <summary>Where the browser comes back for the applications, when the sign-in uses <see cref="Callback"/>.</summary>
    public string? AppsCallbackPath { get; init; }

    /// <summary>What to turn on in the provider's portal for the applications.</summary>
    public string? AppsApis { get; init; }

    public bool Apps => AppNames is not null;

    /// <summary>Where the provider sends the browser back, to declare in its portal.</summary>
    public string Callback => CallbackPath ?? $"/login/provider/{Key}/callback";

    public bool IsApple => Protocol == Protocol.SignInWithApple;

    /// <summary>Stripe: the payment of the offers, no switch (maquette console-integrations-stripe.html).</summary>
    public bool IsStripe => Protocol == Protocol.Stripe;
}

/// <summary>The providers shipped with Linkivi, always listed in the console, by name (maquette console-integrations.html, decision 2).</summary>
internal static class ProviderCatalog
{
    public static readonly IReadOnlyList<ShippedProvider> All =
    [
        new("apple", "Apple", Protocol.SignInWithApple, "https://appleid.apple.com/auth/token", SignIn: true, AppNames: null,
            "Apple Developer", "https://developer.apple.com/account/resources/identifiers/list/serviceId"),
        new("canva", "Canva", Protocol.OAuth2, "https://api.canva.com/rest/v1/oauth/token", SignIn: false, AppNames: "Canva",
            "Canva Developers", "https://www.canva.com/developers/integrations/connect-api", TokenAuth.Basic, "/canva/callback")
        {
            Applications = [Playlists.Contracts.IInstalledApplications.Canva],
        },
        new("facebook", "Facebook", Protocol.OAuth2, "https://graph.facebook.com/v27.0/oauth/access_token", SignIn: true, AppNames: null,
            "Meta for Developers", "https://developers.facebook.com/apps", TokenAuth.Query),
        new("github", "GitHub", Protocol.OAuth2, "https://github.com/login/oauth/access_token", SignIn: true, AppNames: null,
            "GitHub › Developer settings", "https://github.com/settings/developers"),
        new("gitlab", "GitLab", Protocol.OpenIdConnect, "https://gitlab.com/oauth/token", SignIn: true, AppNames: null,
            "GitLab › Applications", "https://gitlab.com/-/user_settings/applications"),
        new("google", "Google", Protocol.OpenIdConnect, "https://oauth2.googleapis.com/token", SignIn: true, AppNames: "Slides, Docs, Sheets, Drive",
            "Google Cloud Console", "https://console.cloud.google.com/apis/credentials")
        {
            Applications = Playlists.Contracts.IInstalledApplications.GoogleApplications,
            AppsCallbackPath = "/google/callback",
            AppsApis = "Google Drive API, Google Slides API, Google Sheets API, Google Picker API",
        },
        new("linkedin", "LinkedIn", Protocol.OpenIdConnect, "https://www.linkedin.com/oauth/v2/accessToken", SignIn: true, AppNames: null,
            "LinkedIn Developers", "https://www.linkedin.com/developers/apps"),
        new("microsoft", "Microsoft", Protocol.OpenIdConnect, "https://login.microsoftonline.com/common/oauth2/v2.0/token", SignIn: true,
            AppNames: "PowerPoint, Excel, OneDrive", "Microsoft Entra", "https://entra.microsoft.com/#view/Microsoft_AAD_RegisteredApps/ApplicationsListBlade"),
        new("slack", "Slack", Protocol.OpenIdConnect, "https://slack.com/api/openid.connect.token", SignIn: true, AppNames: null,
            "Slack API", "https://api.slack.com/apps"),
        new("stripe", "Stripe", Protocol.Stripe, "https://api.stripe.com/v1/account", SignIn: false, AppNames: null,
            "Stripe", "https://dashboard.stripe.com/apikeys", CallbackPath: "/billing/stripe"),
    ];

    public static ShippedProvider? Find(string? key) => All.FirstOrDefault(p => p.Key == key);
}
