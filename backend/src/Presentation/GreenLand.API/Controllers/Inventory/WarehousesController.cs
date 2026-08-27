using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.CreateWarehouse;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.SetWarehouseActive;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouse;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouseManager;
using GreenLand.Application.Features.Inventory.Warehouses.Queries.ListWarehouses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Manages warehouses — the physical or logical locations that hold inventory. Warehouses are
/// never hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/warehouses")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class WarehousesController(ISender sender) : ControllerBase
{
    /// <summary>Lists warehouses, optionally filtered by a code/name search.</summary>
    /// <param name="includeInactive">When true, includes deactivated warehouses in the results.</param>
    /// <param name="search">Case-insensitive substring match against warehouse code or name.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWarehousesQuery(includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new warehouse. The warehouse code must be unique and cannot be changed afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateWarehouseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Updates a warehouse's mutable fields. The warehouse code cannot be changed.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWarehouseCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a warehouse. Deactivated warehouses are excluded from pickers by default.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetWarehouseActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Updates only a warehouse's manager name/contact -- a small, targeted alternative to
    /// <see cref="Update"/> for the common case of fixing a phone number after staff turnover without
    /// round-tripping every other warehouse field.
    /// </summary>
    [HttpPut("{id:guid}/manager")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> UpdateManager(Guid id, [FromBody] UpdateWarehouseManagerRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateWarehouseManagerCommand(id, request.ManagerName, request.ManagerContact), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateWarehouseManagerRequest(string? ManagerName, string? ManagerContact);
