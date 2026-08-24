using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.RecordOnCallResponse;

public sealed record RecordOnCallResponseCommand(Guid ActivationId, DateTimeOffset ResponseTime)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:on-call:write";
}
