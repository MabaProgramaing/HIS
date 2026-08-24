using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Commands.SetLeaveTypeActive;

public sealed record SetLeaveTypeActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:leave-types:write";
}
