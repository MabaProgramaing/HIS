using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.CreateWarehouse;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.SetWarehouseActive;
using GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouse;
using GreenLand.Application.Features.Inventory.Warehouses.Queries.ListWarehouses;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

[ApiController]
[Route("api/v{version:apiVersion}/inventory/warehouses")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WarehousesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWarehousesQuery(includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateWarehouseCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWarehouseCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetWarehouseActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
