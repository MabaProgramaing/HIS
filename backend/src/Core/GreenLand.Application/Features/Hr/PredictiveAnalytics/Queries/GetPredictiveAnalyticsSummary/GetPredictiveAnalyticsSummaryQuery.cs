using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PredictiveAnalytics.DTOs;

namespace GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GetPredictiveAnalyticsSummary;
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]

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
