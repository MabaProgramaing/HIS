using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Positions.Commands.FreezePosition;

public sealed record FreezePositionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:positions:write";
}
