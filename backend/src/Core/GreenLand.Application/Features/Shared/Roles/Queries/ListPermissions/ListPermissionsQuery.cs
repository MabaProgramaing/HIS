using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Shared.Roles.Queries.ListPermissions;

/// <summary>The permission catalog is small and fixed (seeded, not user-managed) -- no pagination needed.</summary>
public sealed record ListPermissionsQuery : IQuery<Result<IReadOnlyCollection<PermissionDto>>>, IRequirePermission
{
    public string PermissionCode => "admin:roles:read";
}

public sealed record PermissionDto(string Code, string Description);
