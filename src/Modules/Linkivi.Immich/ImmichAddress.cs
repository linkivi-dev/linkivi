using System.Net;
using System.Net.Sockets;

namespace Linkivi.Immich;

/// <summary>
/// The address of an Immich server (connexions.md, rule 12): https only, never toward a local network. Checked when typed, and again on each
/// connection once the name is resolved (<see cref="WebImmichServer"/>), so that Linkivi never reads its own network.
/// </summary>
internal static class ImmichAddress
{
    /// <summary>The address, without « /api » nor a final « / », when it is an https address toward a public host; null otherwise.</summary>
    public static Uri? Check(string? address)
    {
        var text = address?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > ImmichAccount.AddressMaxLength
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        var host = uri.IdnHost.TrimEnd('.');
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".home.arpa", StringComparison.OrdinalIgnoreCase)
            || (uri.HostNameType == UriHostNameType.Dns && !host.Contains('.', StringComparison.Ordinal))
            || (uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 && !IsPublic(IPAddress.Parse(uri.Host.Trim('[', ']')))))
        {
            return null;
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.EndsWith("/api", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^4];
        }

        return new UriBuilder(uri) { Path = path }.Uri;
    }

    /// <summary>The address as kept and shown: « https://photos.horizon-sa.ch ».</summary>
    public static string Show(Uri address) => address.GetLeftPart(UriPartial.Path).TrimEnd('/');

    /// <summary>False for loopback, private, link-local, carrier-grade NAT, multicast, reserved, documentation and unspecified addresses.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] switch
            {
                0 or 10 or 127 or >= 224 => false,
                100 when b[1] is >= 64 and <= 127 => false,
                169 when b[1] == 254 => false,
                172 when b[1] is >= 16 and <= 31 => false,
                192 when b[1] == 168 => false,
                192 when b[1] == 0 && b[2] is 0 or 2 => false,
                198 when b[1] is 18 or 19 => false,
                198 when b[1] == 51 && b[2] == 100 => false,
                203 when b[1] == 0 && b[2] == 113 => false,
                _ => true,
            };
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6 || IPAddress.IsLoopback(address) || address.Equals(IPAddress.IPv6Any))
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal
            || (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0d && bytes[3] == 0xb8)
            || (bytes[0] == 0x00 && bytes[1] == 0x64 && bytes[2] == 0xff && bytes[3] == 0x9b));
    }
}
