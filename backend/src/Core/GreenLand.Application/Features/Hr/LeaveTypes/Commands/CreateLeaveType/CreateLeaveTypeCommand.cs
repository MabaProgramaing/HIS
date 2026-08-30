using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Commands.CreateLeaveType;

public sealed record CreateLeaveTypeCommand(string Code, string Name, bool IsPaid, string? ArabicName, bool IsUsedForLateArrivalDeduction = false)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:leave-types:write";
}
