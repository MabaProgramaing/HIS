using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.DTOs;

namespace GreenLand.Application.Features.Shared.Roles.Queries.GetRoleById;

public sealed record GetRoleByIdQuery(Guid Id) : IQuery<Result<RoleDto>>, IRequirePermission
{
    public string PermissionCode => "admin:roles:read";
}
