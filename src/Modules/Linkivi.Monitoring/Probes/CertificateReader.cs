using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Linkivi.Monitoring.Probes;

/// <summary>
/// The end of the certificates of Linkivi's own addresses (administration.md, rule 28). Asked to Caddy on this machine, or to the address
/// itself. With an address « app.… », « admin.… » and « player.… » are read too when they answer; the others are expected to.
/// </summary>
internal sealed class CertificateReader(IOptions<MonitoringOptions> options, IConfiguration configuration)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    public async Task<IReadOnlyList<CertificateReading>> ReadAsync(CancellationToken cancellationToken)
    {
        var found = new List<CertificateReading>();
        foreach (var (host, optional) in Hosts(options.Value.CertificateHosts, configuration["Platform:PublicUrl"]))
        {
            var end = await EndAsync("127.0.0.1", host, cancellationToken).ConfigureAwait(false)
                ?? await EndAsync(host, host, cancellationToken).ConfigureAwait(false);
            if (end is not null || !optional)
            {
                found.Add(new CertificateReading(host, end));
            }
        }

        return found;
    }

    public static IReadOnlyList<(string Host, bool Optional)> Hosts(string? chosen, string? publicUrl)
    {
        if (!string.IsNullOrWhiteSpace(chosen))
        {
            return [.. chosen.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(h => (h, false))];
        }

        if (!Uri.TryCreate(publicUrl, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
        {
            return [];
        }

        return address.Host.StartsWith("app.", StringComparison.Ordinal)
            ? [(address.Host, false), ("admin." + address.Host[4..], true), ("player." + address.Host[4..], true)]
            : [(address.Host, false)];
    }

    private static async Task<DateTimeOffset?> EndAsync(string machine, string host, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Limit);
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(machine, 443, limit.Token).ConfigureAwait(false);

            // Nothing is sent: an expired certificate must be read too, so its validity is not judged here.
            DateTimeOffset? end = null;
            await using var tls = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false, (_, certificate, _, _) =>
            {
                end = certificate is X509Certificate2 read && read.MatchesHostname(host) ? new DateTimeOffset(read.NotAfter) : null;
                return end is not null;
            });
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, limit.Token).ConfigureAwait(false);
            return end;
        }
        catch (Exception error) when (error is SocketException or IOException or AuthenticationException
            || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }
}
