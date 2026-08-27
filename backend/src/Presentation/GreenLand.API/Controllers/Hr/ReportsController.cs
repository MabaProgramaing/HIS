using GreenLand.API.Common;
using GreenLand.API.Extensions;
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
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/reports")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ReportsController(ISender sender) : ControllerBase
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
        return BuildResponse(result, "employee-report", format);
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
        return BuildResponse(result, "workforce-report", format);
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
        return BuildResponse(result, "credentialing-report", format);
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
        return BuildResponse(result, "attendance-report", format);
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
        return BuildResponse(result, "roster-report", format);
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
        return BuildResponse(result, "leave-report", format);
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
        return BuildResponse(result, "payroll-report", format);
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
        return BuildResponse(result, "performance-report", format);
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
        return BuildResponse(result, "training-report", format);
    }

    private static int Page(int pageNumber) => pageNumber == 0 ? 1 : pageNumber;

    private static int Size(int pageSize) => pageSize == 0 ? 50 : pageSize;

    private IActionResult BuildResponse(Result<ReportResultDto> result, string reportName, string? format)
    {
        if (result.IsFailure)
            return result.ToActionResult(this);

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var bytes = CsvExportHelper.ToCsvBytes(result.Value);
            return File(bytes, "text/csv", $"{reportName}-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
        }

        return result.ToActionResult(this);
    }
}
