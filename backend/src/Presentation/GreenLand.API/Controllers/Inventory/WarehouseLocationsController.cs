using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.UpdateWarehouseLocation;
using GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

[ApiController]
[Route("api/v{version:apiVersion}/inventory/warehouses/{warehouseId:guid}/locations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WarehouseLocationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        Guid warehouseId, [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWarehouseLocationsQuery(warehouseId, includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(Guid warehouseId, [FromBody] CreateWarehouseLocationRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateWarehouseLocationCommand(warehouseId, request.Code, request.Name);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{locationId:guid}")]
    public async Task<IActionResult> Update(
        Guid warehouseId, Guid locationId, [FromBody] UpdateWarehouseLocationRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateWarehouseLocationCommand(locationId, request.Name);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{locationId:guid}/active")]
    public async Task<IActionResult> SetActive(
        Guid warehouseId, Guid locationId, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetWarehouseLocationActiveCommand(locationId, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record CreateWarehouseLocationRequest(string Code, string Name);

public sealed record UpdateWarehouseLocationRequest(string Name);
