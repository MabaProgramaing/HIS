using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.PriceLists.Commands.AddPriceListLine;
using GreenLand.Application.Features.Billing.PriceLists.Commands.CreatePriceList;
using GreenLand.Application.Features.Billing.PriceLists.Commands.SetPriceListActive;
using GreenLand.Application.Features.Billing.PriceLists.Queries.GetItemPrice;
using GreenLand.Application.Features.Billing.PriceLists.Queries.ListPriceListLines;
using GreenLand.Application.Features.Billing.PriceLists.Queries.ListPriceLists;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages named price lists and their per-item pricing tiers (spec §17-18 Sales Pricing / Price
/// Lists). Lists are never hard-deleted; use <see cref="SetActive"/> to retire one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/price-lists")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PriceListsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPriceListsQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new price list for one currency.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePriceListCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a price list.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPriceListActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetActiveRequest(bool IsActive);

    /// <summary>Lists the pricing tiers for one price list.</summary>
    [HttpGet("{id:guid}/lines")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListLines(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPriceListLinesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adds one pricing tier -- an item, a price, an optional minimum quantity, and an
    /// effective date range.</summary>
    [HttpPost("{id:guid}/lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddLine(Guid id, [FromBody] AddLineRequest request, CancellationToken cancellationToken)
    {
        var command = new AddPriceListLineCommand(id, request.ItemId, request.Price, request.MinimumQuantity, request.EffectiveFrom, request.EffectiveTo);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record AddLineRequest(Guid ItemId, decimal Price, decimal MinimumQuantity, DateOnly EffectiveFrom, DateOnly? EffectiveTo);

    /// <summary>Resolves the single applicable price for an item/quantity/date -- the best-fit tier
    /// among however many the list carries for that item.</summary>
    [HttpGet("{id:guid}/resolve-price")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ResolvePrice(Guid id, [FromQuery] Guid itemId, [FromQuery] decimal quantity, [FromQuery] DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetItemPriceQuery(id, itemId, quantity, asOfDate), cancellationToken);
        return result.ToActionResult(this);
    }
}
