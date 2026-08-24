using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.CreateOnCallActivation;

public sealed record CreateOnCallActivationCommand(Guid OnCallAssignmentId, DateTimeOffset CallTime)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:on-call:write";
}
