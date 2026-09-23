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
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetWorkloadReportQuery(fromDate, toDate, byStaff, pharmacyLocationId, userId), cancellationToken);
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

    // ---- The rest of §46.3 (HIS-121) --------------------------------------------------------------

    /// <summary>
    /// Consumption cut by medication, product, location or department. The same arithmetic as
    /// <c>consumption</c>, grouped differently — not a second report that could disagree with it.
    /// </summary>
    [HttpGet("consumption/by")]
    public async Task<IActionResult> ConsumptionBy(
        [FromQuery] ConsumptionDimension dimension,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] bool controlledOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetConsumptionByDimensionQuery(
                dimension == default ? ConsumptionDimension.Medication : dimension,
                fromDate, toDate, pharmacyLocationId, controlledOnly, limit == 0 ? 50 : limit),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Fast and slow movers over the period, ranked once and read from both ends.</summary>
    [HttpGet("consumption/movers")]
    public async Task<IActionResult> Movers(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] int count,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetMedicationMoversQuery(fromDate, toDate, pharmacyLocationId, count == 0 ? 10 : count),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The dispensed lines behind one cell of a consumption figure.</summary>
    [HttpGet("consumption/drill")]
    public async Task<IActionResult> ConsumptionDrill(
        [FromQuery] ConsumptionDimension dimension,
        [FromQuery] Guid? groupId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetConsumptionDrillQuery(
                dimension == default ? ConsumptionDimension.Medication : dimension,
                groupId, fromDate, toDate, pharmacyLocationId, limit == 0 ? 200 : limit),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Stock-outs open now and how long each has lasted. Deliberately not a frequency — see
    /// <see cref="StockOutExposureDto"/> for why that number is not computable from what is kept.
    /// </summary>
    [HttpGet("stock-outs")]
    public async Task<IActionResult> StockOuts(
        [FromQuery] Guid? pharmacyLocationId, [FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetStockOutExposureQuery(pharmacyLocationId, limit == 0 ? 100 : limit), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>What each recall reached, by the route it left through, and how much came back.</summary>
    [HttpGet("recall-exposure")]
    public async Task<IActionResult> RecallExposure(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRecallExposureQuery(fromDate, toDate), cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Turnaround at the tail, and the outpatient journey (spec §46.4; HIS-122) -----------------

    /// <summary>
    /// Verification and dispense turnaround with p50, p90 and p99 beside the mean, and the volume
    /// behind each. Filtered by period, location and pharmacist.
    /// </summary>
    [HttpGet("turnaround/percentiles")]
    public async Task<IActionResult> TurnaroundPercentiles(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] Guid? pharmacistUserId,
        [FromQuery] int targetMinutes,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetTurnaroundPercentilesQuery(
                fromDate, toDate, pharmacyLocationId, pharmacistUserId, targetMinutes == 0 ? 60 : targetMinutes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// The outpatient prescription's journey: received, filled, collected. A different report from
    /// the order turnaround above, because the wait at the counter is a step no order-level figure
    /// measures.
    /// </summary>
    [HttpGet("turnaround/outpatient")]
    public async Task<IActionResult> OutpatientTurnaround(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? pharmacyLocationId,
        [FromQuery] int targetMinutes,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetOutpatientTurnaroundQuery(
                fromDate, toDate, pharmacyLocationId, targetMinutes == 0 ? 30 : targetMinutes),
            cancellationToken);

        return result.ToActionResult(this);
    }
}
