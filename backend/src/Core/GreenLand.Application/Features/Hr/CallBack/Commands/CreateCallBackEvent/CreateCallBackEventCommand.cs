using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.CreateCallBackEvent;

public sealed record CreateCallBackEventCommand(Guid EmployeeId, DateTimeOffset CallTime, Guid CalledByEmployeeId, string Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:call-back:write";
}
