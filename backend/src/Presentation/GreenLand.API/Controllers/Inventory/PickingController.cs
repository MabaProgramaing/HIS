using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// The physical work of getting stock off the shelf for an approved requisition. Each line carries a
/// suggested batch — nearest expiry first — but the suggestion is advice: what the picker records as
/// actually taken is what posts to the ledger, because a traceability record that assumes its own
/// suggestion was followed would quietly disagree with the stock on the ward.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/pick-lists")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PickingController(ISender sender) : ControllerBase
{
    /// <summary>
    /// The picking worklist. With no status given, returns lists still needing work (open and in
    /// progress), oldest first.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] PickListStatus? status, [FromQuery] Guid? supplyingWarehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPickListsQuery(status, supplyingWarehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one pick list, with the suggested and actually-picked batch per line.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPickListByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Turns an approved requisition into picking work, suggesting a batch per line. Generating the
    /// list moves no stock — it is instruction, not commitment. Fails if the requisition is not
    /// approved or has nothing left outstanding.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Generate(GeneratePickListCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Records what the picker actually took for one line. Taking a batch other than the suggested one
    /// requires a reason — that is the audit trail explaining why nearest-expiry was not followed,
    /// and without it an override is indistinguishable from a mistake.
    /// </summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/confirm")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ConfirmPick(
        Guid id, Guid lineId, ConfirmPickRequest request, CancellationToken cancellationToken)
    {
        var command = new ConfirmPickCommand(
            id, lineId, request.PickedQuantity, request.PickedStockLotId, request.PickedLotNumber,
            request.PickedExpiryDate, request.PickedLocationId, request.OverrideReason);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ConfirmPickRequest(
        decimal PickedQuantity,
        Guid? PickedStockLotId,
        string? PickedLotNumber,
        DateOnly? PickedExpiryDate,
        Guid? PickedLocationId,
        string? OverrideReason);

    /// <summary>Marks a line unpickable — the shelf was empty, or the stock was not usable.</summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/unavailable")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> MarkUnavailable(
        Guid id, Guid lineId, UnavailableRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkPickLineUnavailableCommand(id, lineId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UnavailableRequest(string Reason);

    /// <summary>
    /// Closes the pick and moves the stock: out of the supplying store's available balance and into
    /// in-transit at the requesting department, which cannot use it until it confirms receipt. Every
    /// line is checked against its picked batch before any of them moves, so an issue cannot half-post.
    /// Fails if nothing was picked, if a line is still pending, or if a picked batch is short.
    /// </summary>
    [HttpPost("{id:guid}/issue")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Issue(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompletePickAndIssueCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
