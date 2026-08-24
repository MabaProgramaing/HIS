using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.GetPlanById;

public sealed record GetPlanByIdQuery(Guid Id) : IQuery<Result<PerformanceImprovementPlanDto>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:read";
}
