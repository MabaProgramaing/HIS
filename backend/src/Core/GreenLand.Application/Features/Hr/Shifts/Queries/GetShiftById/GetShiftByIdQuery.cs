using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Shifts.DTOs;

namespace GreenLand.Application.Features.Hr.Shifts.Queries.GetShiftById;

public sealed record GetShiftByIdQuery(Guid Id) : IQuery<Result<ShiftDto>>, IRequirePermission
{
    public string PermissionCode => "hr:shifts:read";
}
