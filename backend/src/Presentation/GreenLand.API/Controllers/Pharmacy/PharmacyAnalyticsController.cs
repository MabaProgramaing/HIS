using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Analytics;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Pharmacy dashboards and analytics (spec §46). Everything here is computed from the records the
/// earlier phases already keep -- there is no separate analytics store to fall out of step with them.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/analytics")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyAnalyticsController(ISender sender) : ControllerBase
{
    /// <summary>What the pharmacy has to act on right now.</summary>
    [HttpGet("operational")]
    public async Task<IActionResult> Operational(
        [FromQuery] Guid? pharmacyLocationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOperationalDashboardQuery(pharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Overrides, interventions, controlled variances and the clarifications that matter most.</summary>
    [HttpGet("safety")]
    public async Task<IActionResult> Safety(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSafetyDashboardQuery(fromDate, toDate), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Dispensed, returned and wasted by medication over a period.</summary>
    [HttpGet("consumption")]
    public async Task<IActionResult> Consumption(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] bool controlledOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new GetConsumptionReportQuery(
            fromDate, toDate, pharmacyLocationId, controlledOnly, limit == 0 ? 50 : limit);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Verification and dispense turnaround, reported as median as well as mean.</summary>
    [HttpGet("turnaround")]
    public async Task<IActionResult> Turnaround(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] int targetMinutes,
        CancellationToken cancellationToken)
    {
        var query = new GetTurnaroundReportQuery(
            fromDate, toDate, pharmacyLocationId, targetMinutes == 0 ? 60 : targetMinutes);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Workload by location, or by staff member when explicitly asked for.</summary>
    [HttpGet("workload")]
    public async Task<IActionResult> Workload(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] bool byStaff,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkloadReportQuery(fromDate, toDate, byStaff), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The dispense register (spec §46.4): every line that left over a period. With
    /// <c>controlledOnly</c> it is the narcotic register, which is the same question narrowed rather
    /// than a second report that could disagree with this one.
    /// </summary>
    [HttpGet("dispense-register")]
    public async Task<IActionResult> DispenseRegister(
        [FromQuery] DateOnly fromDate,
        [FromQuery] DateOnly toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] bool controlledOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DispenseRegisterQuery(fromDate, toDate, pharmacyLocationId, controlledOnly, limit == 0 ? 1000 : limit),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Returns, waste and witnessed destruction over a period (spec §46.4).</summary>
    [HttpGet("disposals")]
    public async Task<IActionResult> Disposals(
        [FromQuery] DateOnly fromDate,
        [FromQuery] DateOnly toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DisposalReportQuery(fromDate, toDate, pharmacyLocationId, limit == 0 ? 1000 : limit),
            cancellationToken);

        return result.ToActionResult(this);
    }
}
