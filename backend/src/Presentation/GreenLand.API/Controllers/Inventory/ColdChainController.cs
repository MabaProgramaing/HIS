using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.ColdChain;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Cold chain monitoring (spec §27).
///
/// Temperature was previously captured only as a one-off reading at the receiving dock. That says
/// whether a shipment arrived cold; it says nothing about whether the fridge held it afterwards, which
/// is where most cold-chain loss actually happens.
///
/// Readings are append-only and each carries the limits that were in force when it was taken, so a
/// later change to a location's range cannot rewrite whether something was an excursion at the time.
/// An excursion is tracked as an <em>interval</em> rather than a series of incidents: a fridge at 12°C
/// for six hours and one touching 9°C for ninety seconds are different events, and what matters to a
/// vaccine is the duration and the peak, not how many readings someone happened to take.
///
/// Whether stock survived is never inferred. It depends on the product and the manufacturer's
/// stability data, so it takes a reviewer and a written reason.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/cold-chain")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ColdChainController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Where every temperature-controlled location stands right now. Locations nobody has ever read are
    /// included and flagged — a fridge with no readings looks healthy if you only list what was measured.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus([FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetColdChainStatusQuery(warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists readings, newest first.</summary>
    /// <param name="warehouseId">Restricts results to one warehouse.</param>
    /// <param name="locationId">Restricts results to one storage location.</param>
    /// <param name="excursionsOnly">Only readings that were outside the allowed range.</param>
    /// <param name="limit">Maximum readings to return (default 100).</param>
    [HttpGet("readings")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListReadings(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? locationId,
        [FromQuery] bool excursionsOnly,
        [FromQuery] int limit,
        CancellationToken cancellationToken)
    {
        var query = new ListTemperatureReadingsQuery(warehouseId, locationId, excursionsOnly, limit == 0 ? 100 : limit);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records a reading. An out-of-range reading opens or extends the excursion for that location; an
    /// in-range one ends it. The limits are taken from the location and frozen onto the reading.
    /// </summary>
    [HttpPost("readings")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordReading(
        RecordTemperatureReadingCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists excursions, ongoing ones first — a fridge failing now outranks one that failed last week.</summary>
    [HttpGet("excursions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListExcursions(
        [FromQuery] Guid? warehouseId,
        [FromQuery] ExcursionStatus? status,
        [FromQuery] bool unreviewedOnly,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListTemperatureExcursionsQuery(warehouseId, status, unreviewedOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records whether the stock survived. Separately permissioned from taking readings: reading a
    /// thermometer is routine, deciding that stock which sat above range is still safe to give a patient
    /// is a pharmacist's call. The reasoning is required — it is what an inspector asks for.
    /// </summary>
    [HttpPost("excursions/{id:guid}/review")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ReviewExcursion(Guid id, ReviewRequest request, CancellationToken cancellationToken)
    {
        var command = new ReviewTemperatureExcursionCommand(id, request.StockIsUsable, request.ReviewNotes);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ReviewRequest(bool StockIsUsable, string ReviewNotes);
}
