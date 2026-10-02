using System.Net;
using System.Net.Sockets;

namespace GreenLand.Domain.Entities.Integration;

/// <summary>
/// The addresses a client application may call from: single addresses or CIDR ranges, IPv4 or IPv6. A range is stored in
/// one canonical form (<c>203.0.113.0/24</c>; a lone address is a /32 or /128, and host bits are masked off), so the same
/// range typed two ways is one entry and comparison is exact.
/// </summary>
public static class IpAllowList
{
    /// <summary>Canonical form of one entry, or null when it is not an address or range.</summary>
    public static string? Normalize(string? entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return null;

        var text = entry.Trim();
        var slash = text.IndexOf('/');
        var addressText = slash < 0 ? text : text[..slash];

        if (!IPAddress.TryParse(addressText, out var address))
            return null;

        if (address.IsIPv4MappedToIPv6 && slash < 0)
            address = address.MapToIPv4();

        var maxPrefix = address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        var prefix = maxPrefix;

        if (slash >= 0 && (!int.TryParse(text[(slash + 1)..], out prefix) || prefix < 0 || prefix > maxPrefix))
            return null;

        return $"{new IPAddress(Mask(address.GetAddressBytes(), prefix))}/{prefix}";
    }

    /// <summary>Whether <paramref name="address"/> falls inside any of the already-normalised <paramref name="ranges"/>.</summary>
    public static bool Contains(IEnumerable<string> ranges, string? address)
    {
        if (!IPAddress.TryParse(address, out var ip))
            return false;

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        var bytes = ip.GetAddressBytes();

        foreach (var range in ranges)
        {
            var slash = range.IndexOf('/');

            if (slash < 0 || !IPAddress.TryParse(range[..slash], out var network) || !int.TryParse(range[(slash + 1)..], out var prefix))
                continue;

            if (network.AddressFamily != ip.AddressFamily)
                continue;

            if (SamePrefix(bytes, network.GetAddressBytes(), prefix))
                return true;
        }

        return false;
    }

    private static byte[] Mask(byte[] bytes, int prefix)
    {
        var masked = (byte[])bytes.Clone();

        for (var i = 0; i < masked.Length; i++)
        {
            var bitsInThisByte = Math.Clamp(prefix - (i * 8), 0, 8);
            masked[i] &= (byte)(0xFF << (8 - bitsInThisByte));
        }

        return masked;
    }

    private static bool SamePrefix(byte[] a, byte[] b, int prefix)
    {
        var fullBytes = prefix / 8;

        for (var i = 0; i < fullBytes; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        var remainder = prefix % 8;

        if (remainder == 0)
            return true;

        var mask = (byte)(0xFF << (8 - remainder));

        return (a[fullBytes] & mask) == (b[fullBytes] & mask);
    }
}
