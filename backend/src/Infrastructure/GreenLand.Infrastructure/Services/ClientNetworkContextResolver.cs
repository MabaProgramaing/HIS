using System.Net;
using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GreenLand.Infrastructure.Services;

/// <summary>
/// Reads HttpContext.Connection.RemoteIpAddress -- by the time a request reaches here, ASP.NET
/// Core's ForwardedHeadersMiddleware (Program.cs) has already walked and validated any trusted
/// proxy chain and rewritten this to the real client-facing address, or left it as the direct peer
/// address if that peer wasn't a configured trusted proxy. This class's only remaining job is
/// normalization (IPv4-mapped IPv6) and private/loopback classification for display purposes -- it
/// deliberately does not re-parse X-Forwarded-For itself.
/// </summary>
public sealed class ClientNetworkContextResolver(IHttpContextAccessor httpContextAccessor) : IClientNetworkContextResolver
{
    private static readonly (IPAddress Network, int PrefixLength)[] PrivateRanges =
    [
        (IPAddress.Parse("10.0.0.0"), 8),
        (IPAddress.Parse("172.16.0.0"), 12),
        (IPAddress.Parse("192.168.0.0"), 16),
        (IPAddress.Parse("169.254.0.0"), 16),
        (IPAddress.Parse("fc00::"), 7),
        (IPAddress.Parse("fe80::"), 10),
    ];

    public ClientNetworkContext Resolve()
    {
        var address = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress;

        if (address is null)
            return new ClientNetworkContext(null, IsPrivate: false);

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        var isPrivate = IPAddress.IsLoopback(address) || PrivateRanges.Any(range => IsInRange(address, range.Network, range.PrefixLength));

        return new ClientNetworkContext(address.ToString(), isPrivate);
    }

    private static bool IsInRange(IPAddress address, IPAddress network, int prefixLength)
    {
        if (address.AddressFamily != network.AddressFamily)
            return false;

        var addressBytes = address.GetAddressBytes();
        var networkBytes = network.GetAddressBytes();
        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;

        for (var i = 0; i < fullBytes; i++)
        {
            if (addressBytes[i] != networkBytes[i])
                return false;
        }

        if (remainingBits == 0)
            return true;

        var mask = (byte)~(0xFF >> remainingBits);
        return (addressBytes[fullBytes] & mask) == (networkBytes[fullBytes] & mask);
    }
}
