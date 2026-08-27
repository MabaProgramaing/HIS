using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingPools.DTOs;

namespace GreenLand.Application.Features.Hr.StaffingPools.Queries.ListStaffingPools;

public sealed record ListStaffingPoolsQuery(bool? IsActive = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<StaffingPoolDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:read";
}
