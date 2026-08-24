using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Shifts.DTOs;

namespace GreenLand.Application.Features.Hr.Shifts.Queries.ListShifts;

public sealed record ListShiftsQuery(Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<ShiftDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:shifts:read";
}
