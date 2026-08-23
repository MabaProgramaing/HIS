using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.ItemCategories.Commands.CreateItemCategory;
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
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemCategoriesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateItemCategoryCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
