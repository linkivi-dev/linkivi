using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Linkivi.Immich;

/// <summary>
/// The real Immich servers (ADR 0039): each connection checks the IP address it really reaches (no local network, DNS changes covered), no
/// proxy, no redirection followed, the system's certificate check, a time limit and a size limit.
/// </summary>
internal sealed class WebImmichServer : IImmichServer, IDisposable
{
    private const int MaxJsonBytes = 1024 * 1024;

    private readonly HttpClient client;
    private readonly TimeSpan timeout;

    public WebImmichServer(IOptions<ImmichOptions> options)
    {
        timeout = TimeSpan.FromSeconds(Math.Max(1, options.Value.TimeoutSeconds));
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = timeout,
            ConnectCallback = ConnectPublicAsync,
        };
        client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Linkivi-Immich/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<Probe> ProbeAsync(Uri address, string key, CancellationToken cancellationToken)
    {
        var (status, version) = await GetAsync(address, "server/version", null, cancellationToken).ConfigureAwait(false);
        if (status != HttpStatusCode.OK || version is not { } v || !v.TryGetProperty("major", out var majorValue) || !majorValue.TryGetInt32(out var major))
        {
            return new Probe.Unreachable();
        }

        var shown = $"{major}.{Number(v, "minor")}.{Number(v, "patch")}";
        if (major < IImmichServer.OldestMajor)
        {
            return new Probe.TooOld(shown);
        }

        var (keyStatus, me) = await GetAsync(address, "api-keys/me", key, cancellationToken).ConfigureAwait(false);
        if (keyStatus == HttpStatusCode.Unauthorized)
        {
            return new Probe.KeyRefused();
        }

        if (keyStatus != HttpStatusCode.OK || me is not { } apiKey || !apiKey.TryGetProperty("permissions", out var permissions) || permissions.ValueKind != JsonValueKind.Array)
        {
            return new Probe.Unreachable();
        }

        var rights = permissions.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.String).Select(p => p.GetString()!).ToList();
        var (_, user) = await GetAsync(address, "users/me", key, cancellationToken).ConfigureAwait(false);
        var (_, albums) = await GetAsync(address, "albums", key, cancellationToken).ConfigureAwait(false);
        var name = user is { } u && u.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
        return new Probe.Reached(shown, rights, name, albums is { ValueKind: JsonValueKind.Array } list ? list.GetArrayLength() : 0);
    }

    public void Dispose() => client.Dispose();

    private static int Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;

    /// <summary>One answer of the server's API, read as JSON within the limits; a null document when it is not JSON or the server did not answer.</summary>
    private async Task<(HttpStatusCode? Status, JsonElement? Document)> GetAsync(Uri address, string path, string? key, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(ImmichAddress.Show(address) + "/api/" + path));
        if (key is not null)
        {
            request.Headers.Add("x-api-key", key);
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
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException or SocketException or JsonException
            && !cancellationToken.IsCancellationRequested)
        {
            return (null, null);
        }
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
