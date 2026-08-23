using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.ItemCategories.Commands.CreateItemCategory;
using GreenLand.Application.Features.Inventory.ItemCategories.Commands.SetItemCategoryActive;
using GreenLand.Application.Features.Inventory.ItemCategories.Queries.ListItemCategories;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

[ApiController]
[Route("api/v{version:apiVersion}/inventory/item-categories")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ItemCategoriesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemCategoriesQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateItemCategoryCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetItemCategoryActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record SetActiveRequest(bool IsActive);
