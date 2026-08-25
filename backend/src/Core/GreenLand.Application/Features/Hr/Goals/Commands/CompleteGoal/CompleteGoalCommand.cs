using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Goals.Commands.CompleteGoal;

public sealed record CompleteGoalCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:goals:write";
}
