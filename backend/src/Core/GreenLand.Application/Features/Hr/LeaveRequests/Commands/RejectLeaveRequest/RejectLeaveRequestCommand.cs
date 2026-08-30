using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Commands.RejectLeaveRequest;

public sealed record RejectLeaveRequestCommand(Guid LeaveRequestId, Guid ApproverId, string Reason)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:leave-requests:write";
}
