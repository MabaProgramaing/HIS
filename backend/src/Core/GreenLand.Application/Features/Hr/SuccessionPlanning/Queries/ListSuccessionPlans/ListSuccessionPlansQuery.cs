using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionPlans;

public sealed record ListSuccessionPlansQuery(
    Guid? PositionId,
    RiskLevel? RiskOfVacancy,
    bool? IsActive,
    int PageNumber,
    int PageSize) : IQuery<Result<PagedResult<SuccessionPlanDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:read";
}
