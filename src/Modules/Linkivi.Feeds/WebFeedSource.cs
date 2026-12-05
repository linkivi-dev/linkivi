using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;

namespace Linkivi.Feeds;

/// <summary>
/// The protected outgoing calls (applications.md, rule 49; ADR 0024): each connection checks the IP address it really reaches, so
/// redirections and DNS changes are covered; no proxy (it would hide the address); 5 redirections, a time limit and a size limit.
/// </summary>
internal sealed class WebFeedSource : IFeedSource, IDisposable
{
    private readonly HttpClient client;
    private readonly TimeSpan timeout;

    public WebFeedSource(IOptions<FeedOptions> options)
    {
        timeout = TimeSpan.FromSeconds(Math.Max(1, options.Value.TimeoutSeconds));
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = timeout,
            ConnectCallback = ConnectPublicAsync,
        };
        client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Linkivi-Feeds/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/rss+xml, application/atom+xml, application/xml;q=0.9, text/xml;q=0.9, image/*;q=0.8, */*;q=0.5");
    }

    public async Task<Download?> GetAsync(Uri address, int maxBytes, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > maxBytes)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, limit.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                {
                    return null;
                }

                buffer.Write(chunk, 0, read);
            }

            return new Download(buffer.ToArray(), response.Content.Headers.ContentType?.MediaType);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException or SocketException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    public void Dispose() => client.Dispose();

    private static async ValueTask<Stream> ConnectPublicAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host.Trim('[', ']'), out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        var usable = addresses.Where(PublicAddress.IsPublic).ToArray();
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
