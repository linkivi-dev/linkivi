using Linkivi.Google.Contracts;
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
    /// <summary>When the file was last changed; null when it is deleted, in the bin, not shared with the account or of another kind than <see cref="GoogleFileKind"/>.</summary>
    Task<DateTimeOffset?> ChangedAsync(string access, string fileId, CancellationToken cancellationToken);

    /// <summary>The file with its slides or its tabs; null as for <see cref="ChangedAsync"/>.</summary>
    Task<GoogleFound?> FindAsync(string access, string fileId, CancellationToken cancellationToken);

    /// <summary>A slide as an image, never over <paramref name="maxBytes"/> (<see cref="GoogleFileRefusedException"/>).</summary>
    Task<Stream> SlideAsync(string access, string fileId, string slideId, long maxBytes, CancellationToken cancellationToken);

    /// <summary>A document as a PDF; null when it is gone; one Google does not convert throws <see cref="GoogleFileRefusedException"/>.</summary>
    Task<byte[]?> PdfAsync(string access, string fileId, CancellationToken cancellationToken);

    /// <summary>
    /// The cells of a tab, or of a range of it, never over <paramref name="limit"/>, without the rows and the columns hidden in Google; null
    /// when the file is gone.
    /// </summary>
    Task<GoogleCells?> CellsAsync(string access, string fileId, int tab, CellRange? range, CellLimit limit, CancellationToken cancellationToken);

    /// <summary>The content of a file of Google Drive, never over <paramref name="maxBytes"/>; one Google does not give throws <see cref="GoogleFileRefusedException"/>.</summary>
    Task<Stream> ContentAsync(string access, string fileId, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken);

    /// <summary>A small image of the file; null when Google has none.</summary>
    Task<Stream?> ThumbnailAsync(string access, string fileId, bool large, CancellationToken cancellationToken);
}

/// <summary>A file as Google gives it: the slides and the shape of a presentation, or the tabs of a spreadsheet; the pages of a document are only in its PDF.</summary>
internal sealed record GoogleFound(string Id, string Name, DateTimeOffset? UpdatedAt, GoogleFileKind Kind)
{
    public int Width { get; init; }

    public int Height { get; init; }

    public IReadOnlyList<GoogleSlide> Slides { get; init; } = [];

    public IReadOnlyList<GoogleTab> Tabs { get; init; } = [];

    /// <summary>What a file of Google Drive is, its extension from its type, its weight in bytes and, for a video, its length; 0 when Google does not say.</summary>
    public DriveForm? Form { get; init; }

    public string Extension { get; init; } = "";

    public long Size { get; init; }

    public double Seconds { get; init; }
}

/// <summary>The most cells read at once.</summary>
internal sealed record CellLimit(int Rows, int Columns);

/// <summary>The rows as Google shows them; <paramref name="GoneTab"/> when the file is there without this tab; its name and its tabs as they are now.</summary>
internal sealed record GoogleCells(IReadOnlyList<IReadOnlyList<GoogleCell>> Rows, string Name, IReadOnlyList<GoogleTab> Tabs, bool GoneTab = false);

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
