using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GenerateWorkforceRiskNarrative;

public sealed record GenerateWorkforceRiskNarrativeQuery(
    Guid? FacilityId = null,
    Guid? OrgUnitId = null,
    int TurnoverRiskTopN = 20,
    int CredentialRenewalDaysAhead = 90,
    int PayrollAnomalyThresholdPercent = 20,
    int PayrollAnomalyTrailingRunCount = 6) : IQuery<Result<HrReportSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:analytics:read";
}
