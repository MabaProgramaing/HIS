using GreenLand.API.Common;
using GreenLand.API.Extensions;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Application.Features.Hr.Reports.Queries.GetAttendanceReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetCredentialingReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetEmployeeReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetLeaveReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetPerformanceReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetRosterReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetTrainingReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetWorkforceReport;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>
/// Standard HR Reports (spec §106-115) -- one GET endpoint per report family, each accepting the family's
/// own <c>reportType</c> enum plus its filters as query parameters. Every endpoint supports
/// <c>?format=csv</c> (spec §106's "Export: CSV" -- Excel/PDF are not implemented anywhere in this codebase,
/// see <see cref="CsvExportHelper"/>'s own doc comment) returning the identical filtered/paginated rows as a
/// CSV file instead of JSON. Report content itself is entirely computed by the underlying MediatR query
/// handlers under <c>Features/Hr/Reports</c> -- this controller only wires HTTP query parameters to those
/// queries and picks the response format.
///
/// Exports are audited (spec §106 P2 gap-analysis finding "exports are unaudited") directly here, in
/// <see cref="BuildResponseAsync"/> -- the one place that actually decides "this is leaving the system as a
/// file," rather than in every report's own query handler (an ordinary on-screen read stays unaudited by
/// this codebase's existing design, see <c>IAuditableAction</c>'s own doc comment). <see cref="IAuditService"/>/
/// <see cref="ICurrentUserService"/> are injected directly into this controller rather than an Application
/// handler since the export/JSON choice is itself an HTTP-layer decision with no natural command of its own.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/reports")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ReportsController(ISender sender, ICurrentUserService currentUser, IAuditService auditService) : ControllerBase
{
    [HttpGet("employee")]
    public async Task<IActionResult> GetEmployeeReport(
        [FromQuery] EmployeeReportType reportType,
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] DateOnly? periodStart,
        [FromQuery] DateOnly? periodEnd,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetEmployeeReportQuery(reportType, facilityId, orgUnitId, periodStart, periodEnd, Page(pageNumber), Size(pageSize));
        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "employee-report", format, cancellationToken);
    }

    [HttpGet("workforce")]
    public async Task<IActionResult> GetWorkforceReport(
        [FromQuery] WorkforceReportType reportType,
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetWorkforceReportQuery(reportType, periodStart, periodEnd, facilityId, orgUnitId, Page(pageNumber), Size(pageSize));
        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "workforce-report", format, cancellationToken);
    }

    [HttpGet("credentialing")]
    public async Task<IActionResult> GetCredentialingReport(
        [FromQuery] CredentialingReportType reportType,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? facilityId,
        [FromQuery] int daysAhead,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetCredentialingReportQuery(reportType, orgUnitId, facilityId, daysAhead == 0 ? 90 : daysAhead, Page(pageNumber), Size(pageSize));
        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "credentialing-report", format, cancellationToken);
    }

    [HttpGet("attendance")]
    public async Task<IActionResult> GetAttendanceReport(
        [FromQuery] AttendanceReportType reportType,
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? facilityId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetAttendanceReportQuery(reportType, periodStart, periodEnd, orgUnitId, facilityId, Page(pageNumber), Size(pageSize));
        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "attendance-report", format, cancellationToken);
    }

    [HttpGet("roster")]
    public async Task<IActionResult> GetRosterReport(
        [FromQuery] RosterReportType reportType,
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetRosterReportQuery(reportType, periodStart, periodEnd, orgUnitId, Page(pageNumber), Size(pageSize));
        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "roster-report", format, cancellationToken);
    }

    [HttpGet("leave")]
    public async Task<IActionResult> GetLeaveReport(
        [FromQuery] LeaveReportType reportType,
        [FromQuery] int policyYear,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? facilityId,
        [FromQuery] DateOnly? periodStart,
        [FromQuery] DateOnly? periodEnd,
        [FromQuery] int daysAhead,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetLeaveReportQuery(
            reportType, policyYear, orgUnitId, facilityId, periodStart, periodEnd, daysAhead == 0 ? 90 : daysAhead, Page(pageNumber), Size(pageSize));

        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "leave-report", format, cancellationToken);
    }

    [HttpGet("payroll")]
    public async Task<IActionResult> GetPayrollReport(
        [FromQuery] PayrollReportType reportType,
        [FromQuery] Guid payrollRunId,
        [FromQuery] Guid? costCenterId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetPayrollReportQuery(reportType, payrollRunId, costCenterId, Page(pageNumber), Size(pageSize));
        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "payroll-report", format, cancellationToken);
    }

    [HttpGet("performance")]
    public async Task<IActionResult> GetPerformanceReport(
        [FromQuery] PerformanceReportType reportType,
        [FromQuery] Guid? cycleId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? facilityId,
        [FromQuery] decimal highPerformerThreshold,
        [FromQuery] decimal lowPerformerThreshold,
        [FromQuery] bool openPipsOnly,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetPerformanceReportQuery(
            reportType, cycleId, orgUnitId, facilityId,
            highPerformerThreshold == 0 ? 4.0m : highPerformerThreshold,
            lowPerformerThreshold == 0 ? 2.5m : lowPerformerThreshold,
            openPipsOnly, Page(pageNumber), Size(pageSize));

        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "performance-report", format, cancellationToken);
    }

    [HttpGet("training")]
    public async Task<IActionResult> GetTrainingReport(
        [FromQuery] TrainingReportType reportType,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? courseId,
        [FromQuery] DateOnly? periodStart,
        [FromQuery] DateOnly? periodEnd,
        [FromQuery] int daysAhead,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        var query = new GetTrainingReportQuery(
            reportType, orgUnitId, facilityId, employeeId, courseId, periodStart, periodEnd,
            daysAhead == 0 ? 90 : daysAhead, Page(pageNumber), Size(pageSize));

        var result = await sender.Send(query, cancellationToken);
        return await BuildResponseAsync(result, "training-report", format, cancellationToken);
    }

    private static int Page(int pageNumber) => pageNumber == 0 ? 1 : pageNumber;

    private static int Size(int pageSize) => pageSize == 0 ? 50 : pageSize;

    private async Task<IActionResult> BuildResponseAsync(Result<ReportResultDto> result, string reportName, string? format, CancellationToken cancellationToken)
    {
        if (result.IsFailure)
            return result.ToActionResult(this);

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            await auditService.RecordAsync(
                AuditEventTypes.HrReportExported, AuditResults.Success,
                actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
                metadata: $"{{\"reportName\":\"{reportName}\",\"rowCount\":{result.Value.Rows.Count}}}",
                cancellationToken: cancellationToken);

            var bytes = CsvExportHelper.ToCsvBytes(result.Value);
            return File(bytes, "text/csv", $"{reportName}-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
        }

        return result.ToActionResult(this);
    }
}
