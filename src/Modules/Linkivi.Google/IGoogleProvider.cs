using Linkivi.Integrations.Contracts;

namespace Linkivi.Google;

/// <summary>
/// Google's sign-in, or the fake Google of the tests and the demo (« Google:Source »; ADR 0043), with Linkivi's registration at Google as the
/// console gives it (ADR 0035).
/// </summary>
internal interface IGoogleProvider
{
    /// <summary>Where the browser goes to let Linkivi read the files chosen, with the PKCE challenge (S256).</summary>
    string AuthorizeAddress(ProviderCredentials credentials, string state, string challenge, string redirect);

    /// <summary>The account behind an authorization code, or why there is none.</summary>
    Task<GoogleAnswer> ExchangeAsync(ProviderCredentials credentials, string code, string verifier, string redirect, CancellationToken cancellationToken);

    /// <summary>A new access token; null when Google refuses the refresh token. Google not answering throws <see cref="HttpRequestException"/>.</summary>
    Task<GoogleTokens?> RefreshAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken);

    /// <summary>Asks Google to forget an access; a failure is only logged by the caller.</summary>
    Task RevokeAsync(string refreshToken, CancellationToken cancellationToken);
}

/// <summary>
/// The files of the account, in Google or in the fake one. Google not answering throws <see cref="HttpRequestException"/> or
/// <see cref="TaskCanceledException"/>; an access token Google no longer takes throws <see cref="GoogleAccessException"/>.
/// </summary>
internal interface IGoogleFileSource
{
    /// <summary>When the file was last changed; null when it is deleted, in the bin, not shared with the account or not a presentation.</summary>
    Task<DateTimeOffset?> ChangedAsync(string access, string fileId, CancellationToken cancellationToken);

    /// <summary>The presentation and its slides; null as for <see cref="ChangedAsync"/>.</summary>
    Task<GooglePresentation?> FindAsync(string access, string fileId, CancellationToken cancellationToken);

    /// <summary>A slide as an image, never over <paramref name="maxBytes"/> (<see cref="GoogleFileRefusedException"/>).</summary>
    Task<Stream> SlideAsync(string access, string fileId, string slideId, long maxBytes, CancellationToken cancellationToken);

    /// <summary>A small image of the file; null when Google has none.</summary>
    Task<Stream?> ThumbnailAsync(string access, string fileId, CancellationToken cancellationToken);
}

internal sealed record GooglePresentation(string Id, string Name, DateTimeOffset? UpdatedAt, int Width, int Height, IReadOnlyList<GoogleSlide> Slides);

internal sealed record GoogleSlide(string Id, bool Skipped);

/// <summary>What a connection gives: the token to come back with and who the account is.</summary>
internal sealed record GoogleGrant(string RefreshToken, string Subject, string Email);

/// <summary>The account, or a connection refused; <paramref name="Unticked"/> when the box of the access to the files was left empty in Google.</summary>
internal sealed record GoogleAnswer(GoogleGrant? Grant, bool Unticked = false);

/// <summary>An access token; <paramref name="Refresh"/> only when Google replaces the refresh token.</summary>
internal sealed record GoogleTokens(string Access, string? Refresh, TimeSpan Life);

/// <summary>Google no longer takes the access token: the next call asks for a new one.</summary>
internal sealed class GoogleAccessException(string message) : Exception(message);

/// <summary>
/// The settings of Google on the server. The client id and secret are not here: they are plugged in the console, or set as a fallback in
/// <c>Google:ClientId</c> and <c>Google:ClientSecret</c>, which the Integrations module reads (ADR 0035).
/// </summary>
public sealed class GoogleOptions
{
    public const string Section = "Google";

    /// <summary>« Web » (the default) or « Fake » for the tests, the demo and local work.</summary>
    public string Source { get; set; } = "Web";

    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>How often « Mise à jour automatique » runs, in minutes; 0 stops it (the tests run it themselves).</summary>
    public int FollowMinutes { get; set; } = 1;
}
