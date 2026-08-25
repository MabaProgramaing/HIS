using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.ClosePlan;

public sealed record ClosePlanCommand(Guid Id, bool Successful, string? ClosureNotes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:write";
}
