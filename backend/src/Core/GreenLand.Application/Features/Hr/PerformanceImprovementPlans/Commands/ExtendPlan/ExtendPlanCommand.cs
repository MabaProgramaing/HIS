using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.ExtendPlan;

public sealed record ExtendPlanCommand(Guid Id, DateOnly NewEndDate) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:write";
}
