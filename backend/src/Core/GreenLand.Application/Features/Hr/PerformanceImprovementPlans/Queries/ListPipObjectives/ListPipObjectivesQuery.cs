using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.ListPipObjectives;

public sealed record ListPipObjectivesQuery(Guid PlanId) : IQuery<Result<List<PipObjectiveDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:read";
}
