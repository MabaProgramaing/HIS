using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.QualityInspections;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Records the quality decision on received goods. Receiving says what arrived; inspection says
/// whether it may be used — accepted quantity moves out of pending-inspection into available stock,
/// rejected quantity moves into quarantine or rejected, and nothing becomes usable until it does.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/quality-inspections")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class QualityInspectionsController(ISender sender) : ControllerBase
{
    /// <summary>Lists recorded inspections, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against the inspection number.</param>
    /// <param name="afterId">The <c>id</c> of the last inspection from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of inspections to return (default 20).</param>
    /// <param name="goodsReceiptId">Restricts results to the inspections recorded against one receipt.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] Guid? goodsReceiptId,
        CancellationToken cancellationToken)
    {
        var query = new ListQualityInspectionsQuery(search, afterId, pageSize == 0 ? 20 : pageSize, goodsReceiptId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The inspector worklist: goods receipts with batches still awaiting a decision. A receipt whose
    /// remaining batches have all been cleared drops off the list even if its header status has not
    /// yet caught up.
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Pending([FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPendingInspectionsQuery(warehouseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single inspection by id, including its per-batch outcomes.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetQualityInspectionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records the inspection of one or more received batches and posts the resulting stock movements
    /// in the same transaction. Each line's accepted, rejected, and missing quantities must add up to
    /// what the receipt booked for that batch, so nothing is lost between receiving and inspection.
    /// Accepted quantity becomes available; rejected quantity is held in quarantine while its
    /// disposition is undecided, or moves to rejected once decided; missing quantity is written off.
    /// Fails if the receipt does not exist, is voided or already fully inspected, if a batch has
    /// already been inspected, or if the caller received the delivery themselves — segregation of
    /// duties requires a different inspector.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Record(RecordQualityInspectionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Decides where already-rejected material goes — supplier return, disposal, or rework and
    /// re-inspection. This records the decision only; the stock stays where inspection put it until a
    /// supplier return ships it or a release puts it back.
    /// </summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/disposition")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetDisposition(
        Guid id, Guid lineId, SetDispositionRequest request, CancellationToken cancellationToken)
    {
        var command = new SetRejectedDispositionCommand(id, lineId, request.Disposition);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetDispositionRequest(GreenLand.Domain.Entities.Inventory.RejectedMaterialDisposition Disposition);
}
