using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.SupplierItems;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>Supplier-item catalog (spec §35): a supplier's commercial data for an item.</summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/supplier-items")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SupplierItemsController(ISender sender) : ControllerBase
{
    /// <summary>Lists supplier-item links — which suppliers can provide which items, and at what code.</summary>
    /// <param name="supplierId">Restricts results to one supplier.</param>
    /// <param name="itemId">Restricts results to one item.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? supplierId, [FromQuery] Guid? itemId, CancellationToken ct)
    {
        var result = await sender.Send(new ListSupplierItemsQuery(supplierId, itemId), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Links an item to a supplier, recording the supplier's own part number so their quotes and
    /// delivery notes can be matched against our catalogue.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateSupplierItemCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Updates a supplier-item link, typically when the supplier renumbers their catalogue.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateSupplierItemCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Removes the link. Only the association goes — the item and the supplier both remain, as does
    /// any purchasing history between them.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new RemoveSupplierItemCommand(id), ct);
        return result.ToActionResult(this);
    }
}
