using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Commands.CancelLeaveRequest;

public sealed record CancelLeaveRequestCommand(Guid LeaveRequestId, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:leave-requests:write";
}
