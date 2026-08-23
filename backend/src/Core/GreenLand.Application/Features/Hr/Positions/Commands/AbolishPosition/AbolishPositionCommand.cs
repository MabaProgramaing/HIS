using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Positions.Commands.AbolishPosition;

public sealed record AbolishPositionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:positions:write";
}
