using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.ApproveCallBackEvent;

public sealed record ApproveCallBackEventCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:call-back:write";
}
