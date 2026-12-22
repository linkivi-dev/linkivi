using System.Net;
using System.Net.Http.Headers;

namespace Linkivi.Google;

/// <summary>An image Google gives that Linkivi does not take: from another host than Google, not in https, or heavier than a media may be.</summary>
internal sealed class GoogleFileRefusedException(string message) : Exception(message);

/// <summary>
/// Downloads the image of a slide (ADR 0043) into a temporary file: from a Google host in https only, each redirection checked the same way
/// (never followed on its own), and never more than the media library takes for a file of that kind.
/// </summary>
internal sealed class GoogleFileDownload(HttpMessageHandler handler) : IDisposable
{
    private const int MaxRedirections = 5;

    private readonly HttpClient client = new(handler) { Timeout = TimeSpan.FromMinutes(10) };

    public GoogleFileDownload()
        : this(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
    }

    /// <summary>The hosts of the images of Google Slides and Drive: googleusercontent.com, google.com and their subdomains.</summary>
    public static bool Allowed(Uri address) => address.Scheme == Uri.UriSchemeHttps && address.IsDefaultPort && Hosts.Any(h => IsUnder(address.Host, h));

    private static readonly string[] Hosts = ["googleusercontent.com", "google.com"];

    private static bool IsUnder(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);

    /// <summary>The image; <paramref name="access"/> goes with the first request only, never to where it is redirected.</summary>
    public async Task<Stream> GetAsync(string address, long maxBytes, string? access, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            throw new GoogleFileRefusedException("Google gave an address that is not one.");
        }

        for (var hop = 0; ; hop++)
        {
            if (!Allowed(uri))
            {
                throw new GoogleFileRefusedException($"Google gave a file outside its hosts: {uri.Host}.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            if (hop == 0 && access is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            }

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Redirect or HttpStatusCode.RedirectMethod
                or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                if (hop >= MaxRedirections || response.Headers.Location is not { } next)
                {
                    throw new GoogleFileRefusedException("Google redirects the file too many times.");
                }

                uri = next.IsAbsoluteUri ? next : new Uri(uri, next);
                continue;
            }

            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new GoogleFileRefusedException("The image is heavier than a media may be.");
            }

            return await KeepAsync(response.Content, maxBytes, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => client.Dispose();

    /// <summary>The content in a temporary file deleted once closed, cut short as soon as it is heavier than <paramref name="maxBytes"/>.</summary>
    private static async Task<Stream> KeepAsync(HttpContent content, long maxBytes, CancellationToken cancellationToken)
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
                        throw new GoogleFileRefusedException("The image is heavier than a media may be.");
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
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
