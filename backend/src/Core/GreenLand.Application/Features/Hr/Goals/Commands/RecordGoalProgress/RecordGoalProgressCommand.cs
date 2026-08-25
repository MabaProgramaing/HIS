using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Goals.Commands.RecordGoalProgress;

public sealed record RecordGoalProgressCommand(
    Guid GoalId, decimal ProgressPercent, string? Evidence, Guid UpdatedById) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:goals:write";
}
