using System.Net;
using System.Net.Sockets;

namespace Linkivi.Integrations.Added;

/// <summary>
/// The addresses the team types for an added provider (administration.md, rule 17): HTTPS only, and never toward the server's own network.
/// Linkivi calls the discovery, token and profile addresses itself: a private or local address would let the console reach what the
/// Internet cannot (SSRF). Checked when typed, and again on each connection, once the name is resolved.
/// </summary>
internal static class SafeAddress
{
    /// <summary>The address, when it is an absolute HTTPS address toward a public host; null otherwise.</summary>
    public static Uri? Check(string? address)
    {
        if (string.IsNullOrWhiteSpace(address) || address.Length > AddedProvider.AddressMaxLength
            || !Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        var host = uri.IdnHost.TrimEnd('.');
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
            || !host.Contains('.', StringComparison.Ordinal) && uri.HostNameType == UriHostNameType.Dns)
        {
            return null;
        }

        return uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 && !IsPublic(IPAddress.Parse(uri.Host.Trim('[', ']')))
            ? null
            : uri;
    }

    /// <summary>False for loopback, private, link-local, carrier-grade NAT, multicast, reserved and unspecified addresses.</summary>
    public static bool IsPublic(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.None))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] switch
            {
                0 or 10 or 127 => false,
                100 when b[1] is >= 64 and <= 127 => false,
                169 when b[1] == 254 => false,
                172 when b[1] is >= 16 and <= 31 => false,
                192 when b[1] == 168 => false,
                192 when b[1] == 0 && b[2] is 0 or 2 => false,
                198 when b[1] is 18 or 19 || (b[1] == 51 && b[2] == 100) => false,
                203 when b[1] == 0 && b[2] == 113 => false,
                >= 224 => false,
                _ => true,
            };
        }

        var bytes = address.GetAddressBytes();
        return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || (bytes[0] & 0xFE) == 0xFC
            || (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8));
    }

    /// <summary>
    /// The connection of the HTTP client of the added providers: to the first public address of the name, never to a private one, even
    /// when the name points there after the check (DNS rebinding).
    /// </summary>
    public static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken).ConfigureAwait(false);
        var target = addresses.FirstOrDefault(IsPublic)
            ?? throw new HttpRequestException($"{context.DnsEndPoint.Host} has no public address: refused.");
        var socket = new Socket(target.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(new IPEndPoint(target, context.DnsEndPoint.Port), cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
