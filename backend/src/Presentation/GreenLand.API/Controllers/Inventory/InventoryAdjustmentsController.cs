using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.InventoryAdjustments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Controlled ledger corrections (spec §24). No stock balance is ever edited directly — an
/// adjustment carries the mandated before/after data and only posts InventoryTransaction rows after
/// authorization. Large variances route through the shared workflow platform; small ones can be
/// authorized inline by a user holding <c>inventory:adjustments:authorize</c> (a distinct grant
/// from creating them, per segregation of duties).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/adjustments")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryAdjustmentsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] Guid? warehouseId, CancellationToken ct)
    {
        var result = await sender.Send(new ListInventoryAdjustmentsQuery(status, warehouseId), ct);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetInventoryAdjustmentByIdQuery(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateInventoryAdjustmentCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/propose")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Propose(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new ProposeInventoryAdjustmentCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/authorize")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Authorize(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new AuthorizeInventoryAdjustmentCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/post")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Post(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new PostInventoryAdjustmentCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new CancelInventoryAdjustmentCommand(id), ct);
        return result.ToActionResult(this);
    }
}
