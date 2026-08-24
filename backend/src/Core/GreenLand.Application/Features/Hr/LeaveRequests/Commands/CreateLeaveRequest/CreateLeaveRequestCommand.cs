using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveRequests.Commands.CreateLeaveRequest;

public sealed record CreateLeaveRequestCommand(
    Guid EmployeeId, Guid LeaveTypeId, DateOnly StartDate, DateOnly EndDate, bool IsHalfDay, string? Reason, Guid? AttachmentDocumentId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-requests:write";
}
