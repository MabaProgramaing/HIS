using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Goals.Commands.CreateGoal;

public sealed record CreateGoalCommand(
    Guid EmployeeId,
    Guid CycleId,
    GoalLevel Level,
    string Description,
    string Measurement,
    string Target,
    string? Baseline,
    decimal Weight,
    DateOnly DueDate) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:goals:write";
}
