using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Commands.UpdateLeaveType;

public sealed record UpdateLeaveTypeCommand(Guid Id, string Name, bool IsPaid, string? ArabicName, bool IsUsedForLateArrivalDeduction)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:leave-types:write";
}
