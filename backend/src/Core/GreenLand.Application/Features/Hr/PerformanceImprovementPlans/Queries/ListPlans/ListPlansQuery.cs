using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Queries.ListPlans;

public sealed record ListPlansQuery(Guid? EmployeeId, PipOutcome? Outcome, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<PerformanceImprovementPlanDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:performance-improvement-plans:read";
}
