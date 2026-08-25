using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffingStandards.DTOs;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Queries.GetStaffingStandardById;

public sealed record GetStaffingStandardByIdQuery(Guid Id) : IQuery<Result<StaffingStandardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:read";
}
