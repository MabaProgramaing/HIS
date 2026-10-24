using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.DTOs;

namespace GreenLand.Application.Features.Shared.AppUsers.Queries.ListAppUsers;

public sealed record ListAppUsersQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    DeletedFilter DeletedFilter = DeletedFilter.ActiveOnly,
    string? UsernameFilter = null,
    string? EmailFilter = null,
    string? RolesFilter = null)
    : IQuery<Result<PagedResult<AppUserDto>>>, IRequirePermission
{
    public string PermissionCode => "admin:users:read";
}
