namespace GreenLand.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }

    /// <summary>The Session (RefreshToken.FamilyId) this access token was issued under — carried as the JWT's "sid" claim, used to compute "is this the current session" server-side.</summary>
    Guid? SessionId { get; }

    string? Username { get; }

    bool IsAuthenticated { get; }

    IReadOnlyCollection<string> Permissions { get; }

    /// <summary>
    /// Where the current request came from, as observed at the trusted edge of this deployment
    /// (HIS-153) — or <c>null</c> outside an HTTP request, which is what a background sweep or a
    /// seeder looks like.
    ///
    /// <para>
    /// <b>Resolved, never read by hand.</b> This delegates to <see cref="IClientNetworkContextResolver"/>,
    /// which reads <c>Connection.RemoteIpAddress</c> <em>after</em> ASP.NET's
    /// <c>ForwardedHeadersMiddleware</c> has walked the proxy chain against the configured trust list.
    /// Parsing <c>X-Forwarded-For</c> directly would record an attacker-chosen address, which is
    /// <b>worse than recording nothing</b>: a null column is visibly empty, a forged one is quietly
    /// wrong.
    /// </para>
    ///
    /// <para>
    /// A risk signal and a display value, <b>never an identity credential</b> — NAT, corporate egress,
    /// VPN and carrier NAT all sit between this address and a device.
    /// </para>
    /// </summary>
    string? IpAddress { get; }

    bool HasPermission(string permissionCode);
}
