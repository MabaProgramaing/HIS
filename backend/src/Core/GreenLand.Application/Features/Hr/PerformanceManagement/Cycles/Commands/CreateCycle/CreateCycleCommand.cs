using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.CreateCycle;

public sealed record CreateCycleCommand(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal GoalsWeight,
    decimal CompetenciesWeight,
    decimal BehaviorWeight,
    decimal AttendanceWeight) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
