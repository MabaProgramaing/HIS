using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.CompletePipObjective;

public sealed record CompletePipObjectiveCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:write";
}
