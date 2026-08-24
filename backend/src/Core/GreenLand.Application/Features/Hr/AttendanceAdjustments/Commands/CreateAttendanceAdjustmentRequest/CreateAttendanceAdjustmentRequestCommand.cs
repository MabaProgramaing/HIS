using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.CreateAttendanceAdjustmentRequest;

public sealed record CreateAttendanceAdjustmentRequestCommand(
    Guid EmployeeId, DateOnly AttendanceDate, AttendanceAdjustmentType AdjustmentType,
    DateTimeOffset? RequestedCheckInAt, DateTimeOffset? RequestedCheckOutAt, string Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance-adjustments:write";
}
