using System.Net;
using System.Net.Http.Headers;

namespace Linkivi.Google;

/// <summary>A file Google gives that Linkivi does not take: from another host than Google, not in https, or heavier than a media may be.</summary>
internal class GoogleFileRefusedException(string message) : Exception(message);

/// <summary>The file is heavier than a media of its kind may be.</summary>
internal sealed class GoogleFileTooHeavyException(string message) : GoogleFileRefusedException(message);

/// <summary>Google asks to slow down: it takes the calls again a little later.</summary>
internal sealed class GoogleSlowException(TimeSpan? after) : HttpRequestException("Google asks to slow down.")
{
    public TimeSpan? After { get; } = after;
}

/// <summary>
/// Downloads the image of a slide or a file of Google Drive (ADR 0043) into a temporary file: from a Google host in https only, each redirection checked the same way
/// (never followed on its own), and never more than the media library takes for a file of that kind.
/// </summary>
internal sealed class GoogleFileDownload(HttpMessageHandler handler, TimeSpan silence) : IDisposable
{
    private const int MaxRedirections = 5;

    private readonly HttpClient client = new(handler) { Timeout = TimeSpan.FromMinutes(10) };

    public GoogleFileDownload()
        : this(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }, TimeSpan.FromMinutes(1))
    {
    }

    /// <summary>The hosts of the images of Google Slides and of the files of Drive: googleusercontent.com, google.com, their subdomains and the one of the Drive API.</summary>
    public static bool Allowed(Uri address) => address.Scheme == Uri.UriSchemeHttps && address.IsDefaultPort && Hosts.Any(h => IsUnder(address.Host, h));

    private static readonly string[] Hosts = ["googleusercontent.com", "google.com", "www.googleapis.com"];

    private static bool IsUnder(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);

    /// <summary>The image; <paramref name="access"/> goes with the first request only, never to where it is redirected.</summary>
    public async Task<Stream> GetAsync(string address, long maxBytes, string? access, CancellationToken cancellationToken, IProgress<double>? progress = null)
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

            if (!response.IsSuccessStatusCode)
            {
                throw WebGoogleFiles.Judge(response.StatusCode, await BodyAsync(response.Content, cancellationToken).ConfigureAwait(false)) switch
                {
                    WebGoogleFiles.Refusal.Access when access is not null => new GoogleAccessException("Google no longer takes this access token."),
                    WebGoogleFiles.Refusal.NotGiven => new GoogleFileRefusedException("Google does not give this file."),
                    WebGoogleFiles.Refusal.Slow => new GoogleSlowException(response.Headers.RetryAfter?.Delta),
                    _ => new HttpRequestException($"Google answered with HTTP {(int)response.StatusCode}.", null, response.StatusCode),
                };
            }

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new GoogleFileTooHeavyException("The file is heavier than a media may be.");
            }

            return await KeepAsync(response.Content, maxBytes, progress, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => client.Dispose();

    /// <summary>The start of what Google says of a refusal, which gives its reason.</summary>
    private static async Task<string> BodyAsync(HttpContent content, CancellationToken cancellationToken)
    {
        var source = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (source.ConfigureAwait(false))
        {
            var start = new byte[4096];
            var read = await source.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
            return System.Text.Encoding.UTF8.GetString(start, 0, read);
        }
    }

    /// <summary>
    /// The content in a temporary file deleted once closed, cut short as soon as it is heavier than <paramref name="maxBytes"/>, or when Google
    /// gives nothing more for a while: a silent connection never holds up the copies that wait.
    /// </summary>
    private async Task<Stream> KeepAsync(HttpContent content, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var file = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            var source = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (source.ConfigureAwait(false))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await ReadAsync(source, buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (file.Length + read > maxBytes)
                    {
                        throw new GoogleFileTooHeavyException("The file is heavier than a media may be.");
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    if (content.Headers.ContentLength is > 0 and var length)
                    {
                        progress?.Report((double)file.Length / length);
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

    private async Task<int> ReadAsync(Stream source, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        waiting.CancelAfter(silence);
        try
        {
            return await source.ReadAsync(buffer, waiting.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("Google stopped in the middle of a file.");
        }
    }
}
