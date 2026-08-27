using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingPools.DTOs;

namespace GreenLand.Application.Features.Hr.StaffingPools.Queries.GetStaffingPoolById;

public sealed record GetStaffingPoolByIdQuery(Guid Id) : IQuery<Result<StaffingPoolDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing-pools:read";
}
