using System.Net;
using System.Net.Sockets;

namespace GreenLand.Application.Features.Integrations.Webhooks;

/// <summary>
/// Where a webhook may point. The server makes these requests from inside the network, so an address an
/// administrator types must never be able to reach the server's own loopback, the private network or a cloud
/// metadata endpoint (server-side request forgery).
///
/// This is the cheap check made when a subscription is saved. It cannot be the only one -- a name that looks
/// public can resolve to a private address, or change after it was checked -- so the sender validates the
/// address it actually connects to with <see cref="IsPublicAddress"/> too.
/// </summary>
public static class WebhookUrlPolicy
{
    private static readonly string[] InternalSuffixes = [".localhost", ".local", ".internal", ".lan", ".home", ".corp", ".intranet"];

    /// <summary>Null when the URL is acceptable, otherwise why not.</summary>
    public static string? Validate(string? url, bool allowLocalTargets)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return "The URL must be an absolute address such as https://example.com/hooks.";

        if (uri.Scheme != Uri.UriSchemeHttps && !(allowLocalTargets && uri.Scheme == Uri.UriSchemeHttp))
            return "The URL must use https.";

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return "The URL cannot contain a user name or password.";

        if (url.Length > 2000)
            return "The URL is too long.";

        if (allowLocalTargets)
            return null;

        var host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();

        if (IPAddress.TryParse(host.Trim('[', ']'), out var literal))
            return IsPublicAddress(literal) ? null : "The URL points at a private or reserved address.";

        // A single-label name ("intranet", "db") only resolves inside a private network.
        if (host == "localhost" || !host.Contains('.') || InternalSuffixes.Any(suffix => host.EndsWith(suffix, StringComparison.Ordinal)))
            return "The URL must point at a public host name.";

        return null;
    }

    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.None))
            return false;

        var bytes = address.GetAddressBytes();

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsPublicV4(bytes),
            AddressFamily.InterNetworkV6 => IsPublicV6(address, bytes),
            _ => false,
        };
    }

    private static bool IsPublicV4(byte[] b) => !(
        b[0] == 0                                          // "this network"
        || b[0] == 10                                      // private
        || b[0] == 100 && b[1] is >= 64 and <= 127         // carrier-grade NAT
        || b[0] == 127                                     // loopback
        || b[0] == 169 && b[1] == 254                      // link-local, including cloud metadata (169.254.169.254)
        || b[0] == 172 && b[1] is >= 16 and <= 31          // private
        || b[0] == 192 && b[1] == 0 && b[2] is 0 or 2      // IETF protocol assignments, documentation
        || b[0] == 192 && b[1] == 168                      // private
        || b[0] == 198 && b[1] is 18 or 19                 // benchmarking
        || b[0] == 198 && b[1] == 51 && b[2] == 100        // documentation
        || b[0] == 203 && b[1] == 0 && b[2] == 113         // documentation
        || b[0] >= 224);                                   // multicast, reserved, broadcast

    private static bool IsPublicV6(IPAddress address, byte[] b) => !(
        address.IsIPv6LinkLocal
        || address.IsIPv6SiteLocal
        || address.IsIPv6Multicast
        || (b[0] & 0xFE) == 0xFC                            // unique local fc00::/7
        || b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8   // documentation 2001:db8::/32
        || b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xFF && b[3] == 0x9B); // NAT64 64:ff9b::/96 can embed a private v4
}
