namespace Linkivi.Canva;

/// <summary>Canva Connect, or the fake Canva of the tests and the demo (« Canva:Source », ADR 0034).</summary>
internal interface ICanvaProvider
{
    /// <summary>False on a server where Canva is not set up yet (no client id): « Se connecter à Canva » says so.</summary>
    bool IsReady { get; }

    /// <summary>Where the browser goes to let Linkivi read the designs, with the PKCE challenge (S256).</summary>
    string AuthorizeAddress(string state, string challenge, string redirect);

    /// <summary>The account behind an authorization code; null when Canva refuses it or does not answer.</summary>
    Task<CanvaGrant?> ExchangeAsync(string code, string verifier, string redirect, CancellationToken cancellationToken);

    /// <summary>Asks Canva to forget an access; a failure is only logged by the caller.</summary>
    Task RevokeAsync(string refreshToken, CancellationToken cancellationToken);
}

/// <summary>What a connection gives: the token to come back with, who the account is, and the name Canva shows for it.</summary>
internal sealed record CanvaGrant(string RefreshToken, string UserId, string TeamId, string DisplayName);

public sealed class CanvaOptions
{
    public const string Section = "Canva";

    /// <summary>« Web » (the default) or « Fake » for the tests, the demo and local work.</summary>
    public string Source { get; set; } = "Web";

    /// <summary>The client id of Linkivi's integration in Canva's developer portal.</summary>
    public string? ClientId { get; set; }

    /// <summary>Its secret: user-secrets locally, an environment variable on the server, never in the repository.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>The return address declared in Canva's portal; by default this server's « /canva/callback ».</summary>
    public string? RedirectUri { get; set; }

    public int TimeoutSeconds { get; set; } = 10;
}
