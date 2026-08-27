using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetClinicalWorkforceDashboard;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetComplianceDashboard;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetDataQualityDashboard;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboard;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboardSummary;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetPayrollDashboard;
using GreenLand.Application.Features.Hr.Dashboards.Queries.GetTurnoverAnalytics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>HR Dashboards (spec §116-118, §174) -- Executive HR, Clinical Workforce, Payroll, and Compliance.
/// Every figure is computed by reusing an existing report calculator or query handler; see each query
/// handler's own doc comment for exactly what it reuses.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/dashboards")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class DashboardsController(ISender sender) : ControllerBase
{
    [HttpGet("executive")]
    public async Task<IActionResult> GetExecutive(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? facilityId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetExecutiveHrDashboardQuery(periodStart, periodEnd, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("executive/summary")]
    public async Task<IActionResult> GetExecutiveSummary(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? facilityId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetExecutiveHrDashboardSummaryQuery(periodStart, periodEnd, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("clinical-workforce")]
    public async Task<IActionResult> GetClinicalWorkforce(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? facilityId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetClinicalWorkforceDashboardQuery(periodStart, periodEnd, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("payroll")]
    public async Task<IActionResult> GetPayroll(
        [FromQuery] Guid payrollRunId,
        [FromQuery] int trendRunCount,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPayrollDashboardQuery(payrollRunId, trendRunCount == 0 ? 6 : trendRunCount), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("compliance")]
    public async Task<IActionResult> GetCompliance([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetComplianceDashboardQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("turnover-analytics")]
    public async Task<IActionResult> GetTurnoverAnalytics(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? facilityId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTurnoverAnalyticsQuery(periodStart, periodEnd, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("data-quality")]
    public async Task<IActionResult> GetDataQuality([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDataQualityDashboardQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }
}
