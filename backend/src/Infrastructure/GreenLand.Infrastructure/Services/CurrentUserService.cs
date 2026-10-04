using System.Security.Claims;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GreenLand.Infrastructure.Services;

public sealed class CurrentUserService(
    IHttpContextAccessor httpContextAccessor, IClientNetworkContextResolver networkContextResolver) : ICurrentUserService
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var value = User?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public Guid? SessionId
    {
        get
        {
            var value = User?.FindFirstValue(GreenLandClaimTypes.SessionId);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? Username => User?.FindFirstValue(ClaimTypes.Name);

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public IReadOnlyCollection<string> Permissions =>
        User?.FindAll(GreenLandClaimTypes.Permission).Select(c => c.Value).ToList() ?? [];

    /// <summary>
    /// Delegated to the resolver rather than read from <c>httpContextAccessor</c> here (HIS-153). That
    /// class already owns the deployment's IP trust logic — proxy-chain handling, IPv4-mapped-IPv6
    /// normalisation, private-range classification — and a second reader of
    /// <c>Connection.RemoteIpAddress</c> is exactly how two answers to "where did this come from"
    /// start to differ.
    /// </summary>
    public string? IpAddress => networkContextResolver.Resolve().CanonicalIp;

    public bool HasPermission(string permissionCode) => Permissions.Contains(permissionCode);
}
