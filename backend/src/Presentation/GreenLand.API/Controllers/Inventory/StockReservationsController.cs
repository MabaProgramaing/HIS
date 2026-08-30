using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Reservations;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Claims stock for a patient, procedure, department request, or kit. A hard reservation moves the
/// quantity into the Reserved bucket so it cannot be promised to anyone else; a soft one records
/// intent for planning without withholding the stock, so an urgent case is never blocked by a
/// provisional booking.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/reservations")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class StockReservationsController(ISender sender) : ControllerBase
{
    /// <summary>Lists reservations, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against the reservation number.</param>
    /// <param name="afterId">The <c>id</c> of the last reservation from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of reservations to return (default 20).</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="type">Restricts results to one reservation type.</param>
    /// <param name="itemId">Restricts results to one item.</param>
    /// <param name="warehouseId">Restricts results to one warehouse.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] ReservationStatus? status,
        [FromQuery] ReservationType? type,
        [FromQuery] Guid? itemId,
        [FromQuery] Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var query = new ListStockReservationsQuery(
            search, afterId, pageSize == 0 ? 20 : pageSize, status, type, itemId, warehouseId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Reservation pressure per item: what is on hand, what is held hard and soft, and what can still
    /// be promised. Only items with an active reservation appear — the report is about contention.
    /// </summary>
    [HttpGet("coverage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Coverage([FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetReservationCoverageQuery(warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Claims stock. A hard reservation checks availability and posts the hold inside one transaction,
    /// under an advisory lock on the item and warehouse, so two concurrent reservations of the same
    /// constrained stock cannot both succeed. Fails if the item or warehouse does not exist, if the
    /// expiry is already in the past, or if there is not enough available and unreserved stock.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateStockReservationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(List), new { version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Gives up the claim and returns any still-held quantity to available stock. A partially consumed
    /// reservation releases only its remainder; a soft one releases nothing, having withheld nothing.
    /// </summary>
    [HttpPost("{id:guid}/release")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Release(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReleaseStockReservationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Issues held stock to whoever it was held for. The quantity goes straight out of the Reserved
    /// bucket rather than being released to available first — releasing and then issuing would open a
    /// window for another caller to take the very stock the reservation was protecting. Partial
    /// issues are normal; the reservation closes once nothing remains.
    /// </summary>
    [HttpPost("{id:guid}/issue")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Issue(Guid id, IssueReservationRequest request, CancellationToken cancellationToken)
    {
        var command = new ConvertReservationToIssueCommand(
            id, request.Quantity, request.DestinationWarehouseId, request.ReferenceNumber);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record IssueReservationRequest(decimal Quantity, Guid? DestinationWarehouseId, string? ReferenceNumber);

    /// <summary>
    /// Releases every reservation whose expiry has passed, returning how many were reclaimed. A
    /// background sweep does this on a schedule; this is the on-demand equivalent.
    /// </summary>
    [HttpPost("expire-stale")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExpireStale(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RequestReservationExpirySweepCommand(), cancellationToken);
        return result.ToActionResult(this);
    }
}
