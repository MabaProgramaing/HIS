using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Applications.Commands.MoveApplicationStage;

public sealed record MoveApplicationStageCommand(Guid ApplicationId, ApplicationStage Stage, string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:applications:write";
}
