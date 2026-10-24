using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.DTOs;

namespace GreenLand.Application.Features.Shared.Roles.Queries.ListRoles;

public sealed record ListRolesQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    DeletedFilter DeletedFilter = DeletedFilter.ActiveOnly,
    string? NameFilter = null,
    string? DescriptionFilter = null)
    : IQuery<Result<PagedResult<RoleDto>>>, IRequirePermission
{
    public string PermissionCode => "admin:roles:read";
}
