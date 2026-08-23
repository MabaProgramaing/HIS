namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// The canonical client IP as observed at the trusted edge of this deployment (nginx, per
/// docker-compose.yml — see ForwardedHeaders wiring in Program.cs). "CanonicalIp" means the
/// public/egress address the trusted proxy chain reported, not necessarily the device's own
/// address (NAT, corporate egress, VPN, and mobile carrier NAT all sit between them) — display and
/// risk-signal use only, never an identity credential.
/// </summary>
public sealed record ClientNetworkContext(string? CanonicalIp, bool IsPrivate);

/// <summary>
/// Single authoritative place that resolves the calling client's IP for the current HTTP request.
/// Replaces scattered `HttpContext.Connection.RemoteIpAddress` reads so IP trust logic (which
/// proxies to believe, IPv4/IPv6 normalization) lives in exactly one implementation.
/// </summary>
public interface IClientNetworkContextResolver
{
    ClientNetworkContext Resolve();
}
