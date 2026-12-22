using System.Net;

namespace Linkivi.Canva;

/// <summary>A file Canva gives that Linkivi does not take: from another host than Canva, not in https, or heavier than a media may be.</summary>
internal sealed class CanvaFileRefusedException(string message, bool tooHeavy = false) : Exception(message)
{
    public bool TooHeavy => tooHeavy;
}

/// <summary>
/// Downloads a file of an export (ADR 0036) into a temporary file: from a Canva host in https only, each redirection checked the same way
/// (never followed on its own), and never more than the media library takes for a file of that kind.
/// </summary>
internal sealed class CanvaFileDownload(HttpMessageHandler handler) : IDisposable
{
    private const int MaxRedirections = 5;

    private readonly HttpClient client = new(handler) { Timeout = TimeSpan.FromMinutes(10) };

    public CanvaFileDownload()
        : this(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
    }

    /// <summary>canva.com and its subdomains, the hosts of the files of an export.</summary>
    public static bool Allowed(Uri address) =>
        address.Scheme == Uri.UriSchemeHttps && address.IsDefaultPort
        && (address.Host.Equals("canva.com", StringComparison.OrdinalIgnoreCase) || address.Host.EndsWith(".canva.com", StringComparison.OrdinalIgnoreCase));

    public Task<Stream> GetAsync(string address, long maxBytes, CancellationToken cancellationToken) => GetAsync(address, maxBytes, null, cancellationToken);

    /// <summary>The file, <paramref name="progress"/> hearing the share received when the size is given.</summary>
    public async Task<Stream> GetAsync(string address, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            throw new CanvaFileRefusedException("Canva gave an address that is not one.");
        }

        for (var hop = 0; ; hop++)
        {
            if (!Allowed(uri))
            {
                throw new CanvaFileRefusedException($"Canva gave a file outside its hosts: {uri.Host}.");
            }

            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Redirect or HttpStatusCode.RedirectMethod
                or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                if (hop >= MaxRedirections || response.Headers.Location is not { } next)
                {
                    throw new CanvaFileRefusedException("Canva redirects the file too many times.");
                }

                uri = next.IsAbsoluteUri ? next : new Uri(uri, next);
                continue;
            }

            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new CanvaFileRefusedException("The file of the export is heavier than a media may be.", tooHeavy: true);
            }

            return await KeepAsync(response.Content, maxBytes, progress, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => client.Dispose();

    /// <summary>The content in a temporary file deleted once closed, cut short as soon as it is heavier than <paramref name="maxBytes"/>.</summary>
    private static async Task<Stream> KeepAsync(HttpContent content, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var file = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            var source = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (source.ConfigureAwait(false))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (file.Length + read > maxBytes)
                    {
                        throw new CanvaFileRefusedException("The file of the export is heavier than a media may be.", tooHeavy: true);
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    if (content.Headers.ContentLength is > 0 and var size)
                    {
                        progress?.Report((double)file.Length / size);
                    }
                }
            }

            file.Position = 0;
            return file;
        }
        catch
        {
            await file.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
