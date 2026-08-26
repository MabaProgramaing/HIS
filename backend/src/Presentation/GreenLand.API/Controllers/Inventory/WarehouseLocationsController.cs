using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.UpdateWarehouseLocation;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Manages storage locations (bins/shelves/zones) within a warehouse. Location codes are unique
/// per-warehouse, not globally — the same code may exist in two different warehouses. Locations are
/// never hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/warehouses/{warehouseId:guid}/locations")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class WarehouseLocationsController(ISender sender) : ControllerBase
{
    /// <summary>Lists locations within a warehouse.</summary>
    /// <param name="includeInactive">When true, deactivated locations are included (excluded by default).</param>
    /// <param name="search">Case-insensitive substring match against location code or name.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        Guid warehouseId, [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWarehouseLocationsQuery(warehouseId, includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new location in a warehouse. Fails if the warehouse does not exist or the code is already in use within that warehouse.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(Guid warehouseId, [FromBody] CreateWarehouseLocationRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateWarehouseLocationCommand(warehouseId, request.Code, request.Name, request.ArabicName);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Updates a location's name. The location code cannot be changed.</summary>
    [HttpPut("{locationId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(
        Guid warehouseId, Guid locationId, [FromBody] UpdateWarehouseLocationRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateWarehouseLocationCommand(locationId, request.Name, request.ArabicName);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a location. Deactivated locations are excluded from listings by default.</summary>
    [HttpPut("{locationId:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(
        Guid warehouseId, Guid locationId, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetWarehouseLocationActiveCommand(locationId, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record CreateWarehouseLocationRequest(string Code, string Name, string? ArabicName = null);

public sealed record UpdateWarehouseLocationRequest(string Name, string? ArabicName = null);
