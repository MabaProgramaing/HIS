using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforcePlanning.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Queries.GetWorkforcePlanningSummary;

public sealed record GetWorkforcePlanningSummaryQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? FacilityId = null,
    Guid? OrgUnitId = null,
    int RetirementAge = 60,
    int RetirementRiskWindowYears = 5) : IQuery<Result<WorkforcePlanningSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-planning:read";
}
