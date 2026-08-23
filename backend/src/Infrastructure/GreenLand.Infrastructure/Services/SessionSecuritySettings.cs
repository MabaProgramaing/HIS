namespace GreenLand.Infrastructure.Services;

/// <summary>
/// TrustedProxies/TrustedNetworks feed ASP.NET Core's built-in ForwardedHeadersMiddleware (wired in
/// Program.cs) rather than a hand-rolled X-Forwarded-For parser -- that middleware already walks a
/// multi-hop proxy chain and validates each hop against these lists, which is exactly the "only
/// trust forwarded headers from a known proxy" behavior a custom implementation would otherwise have
/// to reproduce. In this deployment the API container has no published port (see docker-compose.yml)
/// -- only the nginx "frontend" container can reach it -- so trusting the Docker Compose private
/// network here does not open a bypass-the-edge spoofing path from the public Internet.
/// </summary>
public sealed class SessionSecuritySettings
{
    public const string SectionName = "SessionSecurity";

    /// <summary>Exact IPs of trusted reverse proxies (rarely needed in this topology; prefer TrustedNetworks).</summary>
    public string[] TrustedProxies { get; init; } = [];

    /// <summary>CIDR ranges of trusted reverse proxies -- the Docker Compose bridge network the nginx "frontend" container runs on.</summary>
    public string[] TrustedNetworks { get; init; } = [];

    public int IdleTimeoutMinutes { get; init; } = 30;

    public int AbsoluteTimeoutDays { get; init; } = 7;
}
