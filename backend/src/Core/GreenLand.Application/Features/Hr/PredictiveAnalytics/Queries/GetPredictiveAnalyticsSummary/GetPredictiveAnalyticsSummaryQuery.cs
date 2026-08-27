using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PredictiveAnalytics.DTOs;

namespace GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GetPredictiveAnalyticsSummary;

public sealed record GetPredictiveAnalyticsSummaryQuery(
    Guid? FacilityId = null,
    Guid? OrgUnitId = null,
    int TurnoverRiskTopN = 20,
    int CredentialRenewalDaysAhead = 90,
    int PayrollAnomalyThresholdPercent = 20,
    int PayrollAnomalyTrailingRunCount = 6) : IQuery<Result<PredictiveAnalyticsSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:analytics:read";
}
