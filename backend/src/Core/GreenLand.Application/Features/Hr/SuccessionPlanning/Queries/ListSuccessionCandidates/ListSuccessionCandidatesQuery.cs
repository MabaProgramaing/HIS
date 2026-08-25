using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Queries.ListSuccessionCandidates;

public sealed record ListSuccessionCandidatesQuery(
    Guid? PlanId,
    Guid? EmployeeId,
    SuccessionReadinessLevel? ReadinessLevel,
    PotentialRating? PotentialRating,
    RiskLevel? RetentionRisk,
    int PageNumber,
    int PageSize) : IQuery<Result<PagedResult<SuccessionCandidateDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:read";
}
