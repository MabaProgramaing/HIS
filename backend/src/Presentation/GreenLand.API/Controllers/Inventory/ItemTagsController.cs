using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.ItemTags.Commands.CreateItemTag;
using GreenLand.Application.Features.Inventory.ItemTags.Commands.SetItemTagActive;
using GreenLand.Application.Features.Inventory.ItemTags.Commands.UpdateItemTag;
using GreenLand.Application.Features.Inventory.ItemTags.Queries.ListItemTags;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Manages item tags -- lightweight, optional labels (e.g. "Cold Chain", "High Value") attachable
/// to any number of items purely to aid search/filter, independent of the mandatory item category.
/// Tags are never hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/item-tags")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ItemTagsController(ISender sender) : ControllerBase
{
    /// <summary>Lists item tags, optionally filtered by a name search.</summary>
    /// <param name="includeInactive">When true, includes deactivated tags in the results.</param>
    /// <param name="search">Case-insensitive substring match against the tag name.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive, [FromQuery] string? search, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemTagsQuery(includeInactive, search), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new item tag. The tag name must be unique.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateItemTagCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Updates an item tag's name.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateItemTagCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates an item tag. Deactivated tags are excluded from pickers by default.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetItemTagActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
