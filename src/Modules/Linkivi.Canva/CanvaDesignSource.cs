using Linkivi.Canva.Contracts;
using Linkivi.Integrations.Contracts;

namespace Linkivi.Canva;

/// <summary>
/// The designs of an account and their exports, in Canva Connect or in the fake Canva (ADR 0036). Canva not answering throws
/// <see cref="HttpRequestException"/> or <see cref="TaskCanceledException"/>; an access token Canva no longer takes throws <see cref="CanvaAccessException"/>.
/// </summary>
internal interface ICanvaDesignSource
{
    /// <summary>A new access token, and the refresh token to keep in place of the one used (Canva gives a new one each time); null when Canva refuses it.</summary>
    Task<CanvaTokens?> RefreshAsync(ProviderCredentials credentials, string refreshToken, CancellationToken cancellationToken);

    /// <summary>The designs, the most recently changed first, at most <see cref="ICanvaDesigns.MaxDesigns"/>.</summary>
    Task<IReadOnlyList<CanvaDesign>> ListAsync(string access, string? search, CancellationToken cancellationToken);

    /// <summary>
    /// The folders and the designs of a folder (« root » for the top of the projects), at most <see cref="ICanvaDesigns.MaxDesigns"/>; null
    /// when the folder is gone or Canva refuses to show it (the account cannot read the folders).
    /// </summary>
    Task<CanvaFolderItems?> FolderAsync(string access, string folderId, CancellationToken cancellationToken);

    /// <summary>The name of a folder; null when it is gone or Canva refuses to show it.</summary>
    Task<string?> FolderNameAsync(string access, string folderId, CancellationToken cancellationToken);

    /// <summary>One design; null when it is no longer in the account.</summary>
    Task<CanvaDesign?> FindAsync(string access, string designId, CancellationToken cancellationToken);

    /// <summary>Asks Canva to export the design, an image per page or, when <paramref name="video"/>, one MP4 of every page; returns the job to follow.</summary>
    Task<string> StartExportAsync(string access, CanvaDesign design, bool video, CancellationToken cancellationToken);

    Task<CanvaJob> JobAsync(string access, string jobId, CancellationToken cancellationToken);

    /// <summary>
    /// The file of a page, from an address the job gave; <see cref="CanvaFileRefusedException"/> past <paramref name="maxBytes"/> or outside Canva.
    /// <paramref name="progress"/> hears the share received when Canva gives the size.
    /// </summary>
    Task<Stream> DownloadAsync(string address, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken);
}

internal sealed record CanvaFolderItems(IReadOnlyList<CanvaFolder> Folders, IReadOnlyList<CanvaDesign> Designs);

internal sealed record CanvaTokens(string Access, string Refresh, TimeSpan Life);

internal enum CanvaJobState
{
    Running,
    Done,
    Failed,
}

/// <summary>An export job: once done, an address per page in Canva's order; once failed, whether Canva refused the design itself.</summary>
internal sealed record CanvaJob(CanvaJobState State, IReadOnlyList<string> Files, bool Refused = false);

/// <summary>Canva no longer takes the access token: the next call asks for a new one.</summary>
internal sealed class CanvaAccessException : Exception
{
    public CanvaAccessException()
    {
    }

    public CanvaAccessException(string message)
        : base(message)
    {
    }

    public CanvaAccessException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
