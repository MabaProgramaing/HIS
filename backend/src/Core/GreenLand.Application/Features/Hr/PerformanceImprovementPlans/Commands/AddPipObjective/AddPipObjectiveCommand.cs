using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.AddPipObjective;

public sealed record AddPipObjectiveCommand(Guid PlanId, string Description, DateOnly TargetDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:write";
}
