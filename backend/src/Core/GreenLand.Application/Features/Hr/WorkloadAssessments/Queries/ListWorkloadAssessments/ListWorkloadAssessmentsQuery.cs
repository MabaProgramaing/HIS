using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.ListWorkloadAssessments;

public sealed record ListWorkloadAssessmentsQuery(
    Guid? OrgUnitId = null,
    DateOnly? PeriodStart = null,
    DateOnly? PeriodEnd = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<WorkloadAssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:read";
}
