using System.Security.Claims;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GreenLand.Infrastructure.Services;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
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

    public bool HasPermission(string permissionCode) => Permissions.Contains(permissionCode);
}
