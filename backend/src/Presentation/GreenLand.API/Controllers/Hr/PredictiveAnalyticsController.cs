using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GenerateWorkforceRiskNarrative;
using GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GetPredictiveAnalyticsSummary;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Predictive Analytics (spec §119, explicitly optional) -- Turnover Risk, Credential Renewal Risk,
/// Training Gap, Understaffing Risk, and Payroll Anomaly Detection, each a documented rule/statistic over
/// real historical data, never a trained model. See <c>GetPredictiveAnalyticsSummaryQueryHandler</c> for
/// every formula and <c>PredictiveAnalyticsSummaryDto.DeferredCapabilities</c> for what this build cannot
/// honestly compute yet.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/predictive-analytics")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PredictiveAnalyticsController(ISender sender) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] int turnoverRiskTopN,
        [FromQuery] int credentialRenewalDaysAhead,
        [FromQuery] int payrollAnomalyThresholdPercent,
        [FromQuery] int payrollAnomalyTrailingRunCount,
        CancellationToken cancellationToken)
    {
        var query = new GetPredictiveAnalyticsSummaryQuery(
            facilityId, orgUnitId,
            turnoverRiskTopN == 0 ? 20 : turnoverRiskTopN,
            credentialRenewalDaysAhead == 0 ? 90 : credentialRenewalDaysAhead,
            payrollAnomalyThresholdPercent == 0 ? 20 : payrollAnomalyThresholdPercent,
            payrollAnomalyTrailingRunCount == 0 ? 6 : payrollAnomalyTrailingRunCount);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("summary/narrative")]
    public async Task<IActionResult> GetSummaryNarrative(
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] int turnoverRiskTopN,
        [FromQuery] int credentialRenewalDaysAhead,
        [FromQuery] int payrollAnomalyThresholdPercent,
        [FromQuery] int payrollAnomalyTrailingRunCount,
        CancellationToken cancellationToken)
    {
        var query = new GenerateWorkforceRiskNarrativeQuery(
            facilityId, orgUnitId,
            turnoverRiskTopN == 0 ? 20 : turnoverRiskTopN,
            credentialRenewalDaysAhead == 0 ? 90 : credentialRenewalDaysAhead,
            payrollAnomalyThresholdPercent == 0 ? 20 : payrollAnomalyThresholdPercent,
            payrollAnomalyTrailingRunCount == 0 ? 6 : payrollAnomalyTrailingRunCount);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
