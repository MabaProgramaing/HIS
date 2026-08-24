using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;

namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.Queries.ListAttendanceAdjustmentApprovals;

public sealed record ListAttendanceAdjustmentApprovalsQuery(Guid AttendanceAdjustmentRequestId)
    : IQuery<Result<List<AttendanceAdjustmentApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance-adjustments:read";
}
