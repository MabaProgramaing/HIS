using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Suppliers.Commands.CreateSupplier;
using GreenLand.Application.Features.Inventory.Suppliers.Commands.SetSupplierActive;
using GreenLand.Application.Features.Inventory.Suppliers.Commands.UpdateSupplier;
using GreenLand.Application.Features.Inventory.Suppliers.Queries.GetSupplierScorecard;
using GreenLand.Application.Features.Inventory.Suppliers.Queries.ListSuppliers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Manages suppliers — the vendors goods can be received from. Suppliers are never hard-deleted;
/// use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/suppliers")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SuppliersController(ISender sender) : ControllerBase
{
    /// <summary>Lists suppliers, optionally filtered by a code/name search.</summary>
    /// <param name="includeInactive">When true, includes deactivated suppliers in the results.</param>
    /// <param name="search">Case-insensitive substring match against supplier code or name.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSuppliersQuery(includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new supplier. The supplier code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateSupplierCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Updates a supplier's mutable fields. The supplier code cannot be changed.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateSupplierCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a supplier. Deactivated suppliers are excluded from pickers by default.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSupplierActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Computes this supplier's data-derived scorecard: delivery timeliness, order fulfillment
    /// completeness, and price consistency, each computed live from purchase order/goods receipt
    /// history. Any criterion with no computable data is flagged HasSufficientData=false rather than
    /// shown as a fabricated score.
    /// </summary>
    [HttpGet("{id:guid}/scorecard")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetScorecard(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSupplierScorecardQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
