using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Linkivi.Immich;

/// <summary>
/// The calls to the real Immich servers (ADR 0039): each connection checks the IP address it really reaches (no local network, DNS changes
/// covered), no proxy, no redirection followed, the system's certificate check, a time limit for an answer and a size limit for JSON.
/// </summary>
internal sealed class ImmichHttp : IDisposable
{
    private const int MaxJsonBytes = 4 * 1024 * 1024;

    private readonly HttpClient client;

    public ImmichHttp(IOptions<ImmichOptions> options)
    {
        Timeout = TimeSpan.FromSeconds(Math.Max(1, options.Value.TimeoutSeconds));
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = Timeout,
            ConnectCallback = ConnectPublicAsync,
        };
        client = new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Linkivi-Immich/1.0");
    }

    /// <summary>The longest wait for an answer to begin.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>One answer of the API, read as JSON within the limits; a null document when it is not JSON, a null status when no answer.</summary>
    public async Task<(HttpStatusCode? Status, JsonElement? Document)> JsonAsync(
        Uri address, string path, string? key, object? body, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        using var request = Request(body is null ? HttpMethod.Get : HttpMethod.Post, address, path, key);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxJsonBytes)
            {
                return (response.StatusCode, null);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            var buffer = new MemoryStream();
            var chunk = new byte[16384];
            int read;
            while ((read = await stream.ReadAsync(chunk, limit.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > MaxJsonBytes)
                {
                    return (response.StatusCode, null);
                }

                buffer.Write(chunk, 0, read);
            }

            using var document = JsonDocument.Parse(buffer.ToArray());
            return (response.StatusCode, document.RootElement.Clone());
        }
        catch (Exception error) when (Failed(error) && !cancellationToken.IsCancellationRequested)
        {
            return (null, null);
        }
    }

    /// <summary>A file of the API, its headers within the time limit; the caller reads then disposes the answer. Null when no answer.</summary>
    public async Task<HttpResponseMessage?> FileAsync(Uri address, string path, string? key, string? range, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        using var request = Request(HttpMethod.Get, address, path, key);
        if (range is not null && RangeHeaderValue.TryParse(range, out var asked))
        {
            request.Headers.Range = asked;
        }

        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
        }
        catch (Exception error) when (Failed(error) && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    public void Dispose() => client.Dispose();

    public static bool Failed(Exception error) => error is HttpRequestException or OperationCanceledException or IOException or SocketException or JsonException;

    private static HttpRequestMessage Request(HttpMethod method, Uri address, string path, string? key)
    {
        var request = new HttpRequestMessage(method, new Uri(ImmichAddress.Show(address) + "/api/" + path));
        if (key is not null)
        {
            request.Headers.Add("x-api-key", key);
        }

        return request;
    }

    private static async ValueTask<Stream> ConnectPublicAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host.Trim('[', ']'), out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        var usable = addresses.Where(ImmichAddress.IsPublic).ToArray();
        if (usable.Length == 0)
        {
            throw new HttpRequestException("The address is not on the public Internet.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(usable, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
