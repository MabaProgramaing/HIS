using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Items.Commands.AddItemTag;
using GreenLand.Application.Features.Inventory.Items.Commands.CreateItem;
using GreenLand.Application.Features.Inventory.Items.Commands.RemoveItemTag;
using GreenLand.Application.Features.Inventory.Items.Commands.SetItemActive;
using GreenLand.Application.Features.Inventory.Items.Commands.UpdateItem;
using GreenLand.Application.Features.Inventory.Items.Queries.GetItemByBarcode;
using GreenLand.Application.Features.Inventory.Items.Queries.GetItem360;
using GreenLand.Application.Features.Inventory.Items.Queries.GetItemById;
using GreenLand.Application.Features.Inventory.Items.Queries.ListItems;
using GreenLand.Application.Features.Inventory.ItemUnitConversions;
using GreenLand.Application.Features.Inventory.StockLots;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Manages items in the inventory item master — the catalog of things that can be received,
/// stocked, and issued. Items are never hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/items")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ItemsController(ISender sender) : ControllerBase
{
    /// <summary>Lists items, optionally filtered by a code/name search, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against item code or name.</param>
    /// <param name="afterId">The <c>id</c> of the last item from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of items to return (default 20).</param>
    /// <param name="tagIds">
    /// When provided, restricts results to items carrying ANY of these tags (OR semantics).
    /// </param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search, [FromQuery] Guid? afterId, [FromQuery] int pageSize,
        [FromQuery] Guid[]? tagIds, CancellationToken cancellationToken)
    {
        var query = new ListItemsQuery(search, afterId, pageSize == 0 ? 20 : pageSize, tagIds);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Item 360 (HIS-064): everything about the item on one read. Carries a weak ETag over the parts
    /// that change; a request with a matching If-None-Match gets 304 and no body.
    /// </summary>
    [HttpGet("{id:guid}/360")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Get360(
        Guid id, [FromQuery] int movementLimit, [FromQuery] int expiringWithinDays, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetItem360Query(id, movementLimit == 0 ? 50 : movementLimit, expiringWithinDays == 0 ? 90 : expiringWithinDays),
            cancellationToken);

        if (result.IsFailure)
            return result.ToActionResult(this);

        Response.Headers.ETag = result.Value.ETag;
        Response.Headers.CacheControl = "private, no-cache";

        if (Request.Headers.IfNoneMatch.Any(tag => string.Equals(tag, result.Value.ETag, StringComparison.Ordinal)))
            return StatusCode(StatusCodes.Status304NotModified);

        return Ok(result.Value);
    }

    /// <summary>Gets a single item by id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetItemByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Looks up a single item by its exact barcode — the entry point for a barcode-scanner-driven
    /// workflow (e.g. receiving, issuing) where the operator scans rather than searches by name.
    /// </summary>
    /// <param name="barcode">The exact barcode to look up.</param>
    [HttpGet("by-barcode")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetByBarcode([FromQuery] string barcode, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetItemByBarcodeQuery(barcode), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Creates a new item. The item code must be unique and cannot be changed afterward. An optional
    /// units-per-carton conversion factor lets PO/goods-receipt lines for this item be entered by
    /// carton instead of base unit.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateItemCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Updates an item's mutable fields. The item code cannot be changed.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateItemCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates an item. Deactivated items are excluded from pickers by default.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetItemActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Attaches a tag to an item. Attaching a tag that is already attached succeeds as a no-op.
    /// </summary>
    [HttpPost("{id:guid}/tags/{tagId:guid}")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddTag(Guid id, Guid tagId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddItemTagCommand(id, tagId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Detaches a tag from an item.</summary>
    [HttpDelete("{id:guid}/tags/{tagId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RemoveTag(Guid id, Guid tagId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveItemTagCommand(id, tagId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists this item's stock lots/batches with on-hand quantity, expiry and manufacturer.</summary>
    [HttpGet("{id:guid}/stock-lots")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListStockLots(Guid id, [FromQuery] bool includeEmpty, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemStockLotsQuery(id, includeEmpty), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists this item's serial-controlled units with their current status and location.</summary>
    [HttpGet("{id:guid}/stock-serials")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListStockSerials(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemStockSerialsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists this item's defined unit conversions (spec §7.2).</summary>
    [HttpGet("{id:guid}/unit-conversions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListUnitConversions(Guid id, [FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemUnitConversionsQuery(id, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Defines a new unit conversion for this item.</summary>
    [HttpPost("{id:guid}/unit-conversions")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateUnitConversion(Guid id, [FromBody] CreateItemUnitConversionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command with { ItemId = id }, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Retires a unit conversion (only allowed before the item has stock transactions).</summary>
    [HttpDelete("{id:guid}/unit-conversions/{conversionId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeactivateUnitConversion(Guid id, Guid conversionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateItemUnitConversionCommand(conversionId), cancellationToken);
        return result.ToActionResult(this);
    }
}
