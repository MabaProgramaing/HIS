using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.ApproveAttendanceAdjustment;

public sealed record ApproveAttendanceAdjustmentCommand(Guid AttendanceAdjustmentRequestId, Guid ApproverId, string? Comments)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:attendance-adjustments:write";
}
