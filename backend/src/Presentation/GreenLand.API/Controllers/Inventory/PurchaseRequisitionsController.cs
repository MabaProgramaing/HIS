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
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] Guid? departmentWarehouseId, [FromQuery] bool mineOnly, CancellationToken ct)
    {
        var result = await sender.Send(new ListPurchaseRequisitionsQuery(status, departmentWarehouseId, mineOnly), ct);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetPurchaseRequisitionByIdQuery(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreatePurchaseRequisitionCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] UpdatePurchaseRequisitionDraftCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new SubmitPurchaseRequisitionCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/decision")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Decision(Guid id, [FromBody] RecordPurchaseRequisitionApprovalOutcomeCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new CancelPurchaseRequisitionCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/lines/{lineId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelLine(Guid id, Guid lineId, CancellationToken ct)
    {
        var result = await sender.Send(new CancelPurchaseRequisitionLineCommand(id, lineId), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/lines/{lineId:guid}/reduce")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReduceLine(Guid id, Guid lineId, [FromBody] ReduceLineRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new ReducePurchaseRequisitionLineCommand(id, lineId, request.NewQuantity), ct);
        return result.ToActionResult(this);
    }
}

public sealed record ReduceLineRequest(decimal NewQuantity);
