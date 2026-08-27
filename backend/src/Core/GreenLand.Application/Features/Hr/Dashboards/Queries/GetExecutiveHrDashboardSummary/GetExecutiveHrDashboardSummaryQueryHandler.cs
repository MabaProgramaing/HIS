using System.Globalization;
using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboard;
using MediatR;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboardSummary;

/// <summary>
/// AI Report Summary (spec §160) over the Executive HR Dashboard. Composes
/// <see cref="GetExecutiveHrDashboardQueryHandler"/> directly (rather than re-dispatching through MediatR) so
/// this query is authorized exactly once, then hands its already-computed, already-authorized figures to
/// <see cref="IHrInsightsAiService"/> for a narrative summary -- the AI never sees or touches raw employee
/// data, only the same aggregate numbers the dashboard itself already renders.
/// </summary>
public sealed class GetExecutiveHrDashboardSummaryQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, IHrInsightsAiService aiService)
    : IRequestHandler<GetExecutiveHrDashboardSummaryQuery, Result<HrReportSummaryDto>>
{
    private const string SystemPrompt =
        "You are an HR analyst assistant summarizing hospital workforce metrics for a hospital executive. " +
        "Write 3-5 concise, factual sentences highlighting the most notable figures and risks. " +
        "Do not recommend or imply any decision about a specific employee, such as termination, discipline, " +
        "hiring rejection, salary reduction, or promotion denial -- discuss only aggregate, organization-wide figures.";

    public async Task<Result<HrReportSummaryDto>> Handle(GetExecutiveHrDashboardSummaryQuery request, CancellationToken cancellationToken)
    {
        var dashboardHandler = new GetExecutiveHrDashboardQueryHandler(dbContext, dateTimeProvider);
        var dashboardResult = await dashboardHandler.Handle(
            new GetExecutiveHrDashboardQuery(request.PeriodStart, request.PeriodEnd, request.FacilityId), cancellationToken);

        if (dashboardResult.IsFailure)
            return Result.Failure<HrReportSummaryDto>(dashboardResult.Errors);

        var userPrompt = BuildPrompt(dashboardResult.Value);

        var summaryResult = await aiService.GenerateAsync(SystemPrompt, userPrompt, jsonMode: false, cancellationToken);

        return summaryResult.IsFailure
            ? Result.Failure<HrReportSummaryDto>(summaryResult.Errors)
            : Result.Success(new HrReportSummaryDto(summaryResult.Value));
    }

    private static string BuildPrompt(ExecutiveHrDashboardDto dto)
    {
        var culture = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();

        sb.AppendLine(string.Create(culture, $"Period: {dto.PeriodStart:yyyy-MM-dd} to {dto.PeriodEnd:yyyy-MM-dd}"));
        sb.AppendLine(string.Create(culture, $"Headcount: {dto.Headcount}"));
        sb.AppendLine(string.Create(culture, $"FTE: {dto.Fte}"));
        sb.AppendLine($"Vacancy Rate: {Format(dto.VacancyRatePercent)}%");
        sb.AppendLine($"Turnover Rate: {Format(dto.TurnoverRatePercent)}%");
        sb.AppendLine($"Retention Rate: {Format(dto.RetentionRatePercent)}%");
        sb.AppendLine($"Absenteeism Rate: {Format(dto.AbsenteeismRatePercent)}%");
        sb.AppendLine(string.Create(culture, $"Overtime Hours: {dto.OvertimeHours}"));
        sb.AppendLine(string.Create(culture, $"Overtime Cost: {dto.OvertimeCost}"));
        sb.AppendLine(string.Create(culture, $"Labor Cost: {dto.LaborCost}"));
        sb.AppendLine(string.Create(culture, $"Payroll Cost: {dto.PayrollCost}"));
        sb.AppendLine(string.Create(culture, $"Open Requisitions: {dto.OpenRequisitionCount}"));
        sb.AppendLine($"Training Compliance: {Format(dto.TrainingCompliancePercent)}%");
        sb.AppendLine($"Average Performance Rating: {Format(dto.AveragePerformanceRating)}");
        sb.AppendLine($"Credential Compliance: {Format(dto.CredentialCompliancePercent)}%");

        return sb.ToString();
    }

    private static string Format(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "N/A";
}
