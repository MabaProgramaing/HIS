using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListPrivilegeRequests;

public sealed record ListPrivilegeRequestsQuery(
    Guid? EmployeeId = null, PrivilegeRequestStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<PrivilegeRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:read";
}
