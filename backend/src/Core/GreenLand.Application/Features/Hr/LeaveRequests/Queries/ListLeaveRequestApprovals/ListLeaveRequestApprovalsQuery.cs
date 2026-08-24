using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveRequests.DTOs;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Queries.ListLeaveRequestApprovals;

public sealed record ListLeaveRequestApprovalsQuery(Guid LeaveRequestId) : IQuery<Result<List<LeaveRequestApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-requests:read";
}
