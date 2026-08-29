using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.PurchaseRequisitions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Purchase requisitions (spec §6.1, §6.2) — a department's demand document. It never moves stock.
/// On submit it emits a domain event the shared workflow platform routes for approval; the outcome
/// is recorded idempotently. Submitting is a distinct permission from creating, and approving is a
/// third distinct permission (segregation of duties).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/requisitions")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PurchaseRequisitionsController(ISender sender) : ControllerBase
{
    /// <summary>Lists requisitions.</summary>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="departmentWarehouseId">Restricts results to one requesting department.</param>
    /// <param name="mineOnly">Only requisitions raised by the calling user.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] Guid? departmentWarehouseId, [FromQuery] bool mineOnly, CancellationToken ct)
    {
        var result = await sender.Send(new ListPurchaseRequisitionsQuery(status, departmentWarehouseId, mineOnly), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one requisition with its lines and approval state.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetPurchaseRequisitionByIdQuery(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Raises a draft requisition. Creating is a separate permission from submitting, so a
    /// storekeeper can prepare a request that somebody else puts forward.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreatePurchaseRequisitionCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Edits a draft. Only a draft is editable; once submitted the document is fixed.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] UpdatePurchaseRequisitionDraftCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Submits the requisition for approval, emitting the domain event the workflow platform routes.
    /// Where no workflow definition is published the requisition waits for an inline decision.
    /// </summary>
    [HttpPost("{id:guid}/submit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new SubmitPurchaseRequisitionCommand(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records the approval outcome. Idempotent by design: the workflow platform delivers at least
    /// once, so a replayed decision must not double-apply.
    /// </summary>
    [HttpPost("{id:guid}/decision")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Decision(Guid id, [FromBody] RecordPurchaseRequisitionApprovalOutcomeCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    /// <summary>Withdraws the requisition. Nothing was ordered, so nothing has to be unwound.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new CancelPurchaseRequisitionCommand(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Drops one line without cancelling the whole requisition — the usual outcome when an approver
    /// accepts most of a request but refuses one item.
    /// </summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelLine(Guid id, Guid lineId, CancellationToken ct)
    {
        var result = await sender.Send(new CancelPurchaseRequisitionLineCommand(id, lineId), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Cuts a line's quantity. Kept distinct from cancelling it: a part-approval and a refusal mean
    /// different things to whoever reads the requisition later.
    /// </summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/reduce")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReduceLine(Guid id, Guid lineId, [FromBody] ReduceLineRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new ReducePurchaseRequisitionLineCommand(id, lineId, request.NewQuantity), ct);
        return result.ToActionResult(this);
    }
}

public sealed record ReduceLineRequest(decimal NewQuantity);
