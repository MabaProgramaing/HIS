using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.GetAttendanceAdjustmentRequestById;

public sealed record GetAttendanceAdjustmentRequestByIdQuery(Guid Id) : IQuery<Result<AttendanceAdjustmentRequestDto>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance-adjustments:read";
}
