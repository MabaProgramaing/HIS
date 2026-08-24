using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.UpdateCycleWeights;

public sealed record UpdateCycleWeightsCommand(
    Guid Id,
    decimal GoalsWeight,
    decimal CompetenciesWeight,
    decimal BehaviorWeight,
    decimal AttendanceWeight) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
