using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Application.Features.Hr.PredictiveAnalytics.DTOs;
using GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GetPredictiveAnalyticsSummary;
using MediatR;

namespace GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GenerateWorkforceRiskNarrative;

/// <summary>
/// AI "Workforce Forecasting" (spec §160) -- deliberately NOT a real forecast. No historical time series
/// exists to project forward from (see <see cref="PredictiveAnalyticsSummaryDto.DeferredCapabilities"/>), so
/// this narrates today's already-computed risk indicators (turnover risk, credential renewal, training gap,
/// understaffing, payroll anomalies) as a present-day snapshot -- a deliberate scope decision confirmed with
/// the user rather than fabricating a projection the data cannot support. Composes
/// <see cref="GetPredictiveAnalyticsSummaryQueryHandler"/> directly (authorization runs once); the AI never
/// recommends or implies a decision about any specific named employee.
/// </summary>
public sealed class GenerateWorkforceRiskNarrativeQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, IHrInsightsAiService aiService)
    : IRequestHandler<GenerateWorkforceRiskNarrativeQuery, Result<HrReportSummaryDto>>
{
    private const string SystemPrompt =
        "You are an HR workforce analyst for a hospital. You are given TODAY'S already-computed risk " +
        "indicators (turnover risk scores, credential renewal risk, training gap, understaffing, payroll " +
        "anomalies) -- this is a present-day snapshot, not historical trend data, so you must NOT claim to " +
        "forecast or predict the future; describe only what these numbers show right now. Write 3-6 concise " +
        "sentences highlighting the most significant current risks. You may reference an org unit or role by " +
        "name, but never recommend or imply a decision (termination, discipline, compensation change) about " +
        "any specific named individual -- discuss individuals only in terms of a retention conversation being " +
        "warranted, never a punitive action.";

    public async Task<Result<HrReportSummaryDto>> Handle(GenerateWorkforceRiskNarrativeQuery request, CancellationToken cancellationToken)
    {
        var summaryHandler = new GetPredictiveAnalyticsSummaryQueryHandler(dbContext, dateTimeProvider);
        var summaryResult = await summaryHandler.Handle(
            new GetPredictiveAnalyticsSummaryQuery(
                request.FacilityId, request.OrgUnitId, request.TurnoverRiskTopN, request.CredentialRenewalDaysAhead,
                request.PayrollAnomalyThresholdPercent, request.PayrollAnomalyTrailingRunCount),
            cancellationToken);

        if (summaryResult.IsFailure)
            return Result.Failure<HrReportSummaryDto>(summaryResult.Errors);

        var userPrompt = BuildPrompt(summaryResult.Value);

        var generationResult = await aiService.GenerateAsync(SystemPrompt, userPrompt, jsonMode: false, cancellationToken);

        return generationResult.IsFailure
            ? Result.Failure<HrReportSummaryDto>(generationResult.Errors)
            : Result.Success(new HrReportSummaryDto(generationResult.Value));
    }

    private static string BuildPrompt(PredictiveAnalyticsSummaryDto dto)
    {
        var sb = new StringBuilder();

        sb.AppendLine($"As of: {dto.AsOf:yyyy-MM-dd}");
        sb.AppendLine();
        sb.AppendLine($"Turnover Risk (top {dto.TurnoverRisk.Count} by score):");
        foreach (var row in dto.TurnoverRisk.Take(10))
            sb.AppendLine($"- {row.EmployeeName} ({row.OrgUnitName}): risk score {row.RiskScore}, tenure {row.TenureMonths} months, {row.RecentAbsenceDays} recent unexcused absence days");

        sb.AppendLine();
        sb.AppendLine($"Credential Renewal Risk: {dto.CredentialRenewalRiskCount} employees with credentials expiring soon");
        sb.AppendLine($"Training Gap: {(dto.TrainingGapPercent is null ? "N/A" : $"{dto.TrainingGapPercent}%")}");

        sb.AppendLine();
        sb.AppendLine("Understaffing Risk:");
        foreach (var row in dto.UnderstaffingRisk.Take(10))
            sb.AppendLine($"- {row.OrgUnitName} / {row.JobName}: required {row.RequiredHeadcount}, current {row.CurrentHeadcount}, gap {row.Gap}");

        sb.AppendLine();
        sb.AppendLine("Payroll Anomalies:");
        foreach (var row in dto.PayrollAnomalies.Take(10))
            sb.AppendLine($"- {row.CostCenterName}: latest {row.LatestTotal}, trailing average {row.TrailingAverage}, deviation {row.DeviationPercent}%");

        return sb.ToString();
    }
}
