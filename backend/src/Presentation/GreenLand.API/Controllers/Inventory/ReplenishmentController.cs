using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Replenishment;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Par levels and two-bin kanban (spec §23).
///
/// Par levels exist because the item-level minimum is a single global number, and a hospital does not
/// stock a ward the way it stocks the main store — the same item can sensibly sit at 500 in central
/// stores and 12 on a ward trolley. Where a par level is configured it governs the shortage report for
/// that warehouse; the item minimum stays the fallback for locations nobody has configured.
///
/// Kanban is the same problem answered differently. Par levels need someone to read a report; a
/// two-bin loop needs nobody to read anything — stock is drawn from one bin while the other stands
/// full, and the empty bin <em>is</em> the signal. That is why wards run on kanban, and why flagging a
/// bin empty is the lightest permission here: it is a storekeeper turning a card, not a controller
/// setting policy.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/replenishment")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ReplenishmentController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Lists par levels with what is actually on the shelf against each, so the configured level and
    /// the real level are read side by side.
    /// </summary>
    /// <param name="warehouseId">Restricts results to one warehouse.</param>
    /// <param name="itemId">Restricts results to one item.</param>
    /// <param name="method">Restricts results to par-level or kanban locations.</param>
    /// <param name="breachedOnly">Only levels currently at or below their reorder point.</param>
    /// <param name="includeInactive">Include levels that have been switched off.</param>
    [HttpGet("par-levels")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListParLevels(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? itemId,
        [FromQuery] ReplenishmentMethod? method,
        [FromQuery] bool breachedOnly,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var query = new ListStockParLevelsQuery(warehouseId, itemId, method, breachedOnly, includeInactive);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets the level an item should be kept at in one warehouse.</summary>
    [HttpPost("par-levels")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreateParLevel(
        CreateStockParLevelCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adjusts a par level. Recorded as a review, so the review date does not go stale.</summary>
    [HttpPut("par-levels/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> UpdateParLevel(Guid id, UpdateParLevelRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateStockParLevelCommand(id, request.ReorderPoint, request.ParQuantity, request.SafetyStock, request.Notes);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Switches a par level off, falling that warehouse back to the item-level minimum.</summary>
    [HttpPost("par-levels/{id:guid}/deactivate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> DeactivateParLevel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateStockParLevelCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Lists kanban bins, empty ones first — those are the bins somebody has to act on.</summary>
    [HttpGet("kanban-bins")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListBins(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? itemId,
        [FromQuery] KanbanBinState? state,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListKanbanBinsQuery(warehouseId, itemId, state), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Adds a physical bin to a kanban loop. Only valid on a kanban-method par level.</summary>
    [HttpPost("kanban-bins")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreateBin(CreateKanbanBinCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The kanban signal: the bin ran dry. This is the whole mechanism — a person, a time and a bin,
    /// rather than a threshold nobody was watching.
    /// </summary>
    [HttpPost("kanban-bins/{id:guid}/empty")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> EmptyBin(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EmptyKanbanBinCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Links the requisition raised to refill an empty bin.</summary>
    [HttpPost("kanban-bins/{id:guid}/replenishing")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> MarkReplenishing(Guid id, ReplenishingRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkKanbanBinReplenishingCommand(id, request.RequisitionId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The bin came back full and goes to the back of the loop.</summary>
    [HttpPost("kanban-bins/{id:guid}/refill")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RefillBin(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RefillKanbanBinCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Days of cover per item and warehouse (spec §46.3): available stock over the recent daily rate of
    /// issue, the supplier's measured lead time, and whether one outlasts the other. The pharmacy
    /// shortage board shows the same figure, read through the stock gateway.
    /// </summary>
    /// <param name="warehouseId">One warehouse, or every warehouse the caller may see.</param>
    /// <param name="itemIds">Restricts the answer to these items.</param>
    /// <param name="windowDays">How many days of issues the daily rate is averaged over (default 30).</param>
    [HttpGet("stock-cover")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStockCover(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid[]? itemIds,
        [FromQuery] int windowDays = StockCoverReader.DefaultWindowDays,
        CancellationToken cancellationToken = default)
    {
        var query = new GetStockCoverQuery(warehouseId, itemIds is { Length: > 0 } ? itemIds : null, windowDays);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Planning suggestions (spec §19) ---------------------------------------------------------

    /// <summary>
    /// Recomputes the replenishment suggestions (spec §19.1). Open suggestions are replaced; ones a
    /// planner has already accepted, overridden or dismissed are decisions and are kept.
    /// </summary>
    [HttpPost("suggestions/generate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateSuggestions([FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GenerateReplenishmentSuggestionsCommand(warehouseId), cancellationToken);
        return result.IsSuccess ? Ok(new { count = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>
    /// Lists suggestions with the inputs each was computed from, so a planner can judge the
    /// recommendation rather than take it on trust (spec §19.3). Defaults to the open worklist.
    /// </summary>
    [HttpGet("suggestions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListSuggestions(
        [FromQuery] Guid? warehouseId,
        [FromQuery] Domain.Entities.Inventory.ReplenishmentSuggestionStatus? status,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListReplenishmentSuggestionsQuery(warehouseId, status), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Takes a suggestion up, optionally at a different quantity with a reason. Raises a draft
    /// requisition that follows the normal approval route — a suggestion is not itself a purchase
    /// commitment (spec §19.3), and an override keeps the original recommendation beside it.
    /// </summary>
    [HttpPost("suggestions/{id:guid}/accept")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AcceptSuggestion(
        Guid id, [FromBody] AcceptSuggestionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AcceptReplenishmentSuggestionCommand(id, request.FacilityId, request.OverrideQuantity, request.OverrideReason),
            cancellationToken);

        return result.IsSuccess ? Ok(new { requisitionId = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Judges a suggestion unnecessary, with a reason so it is not simply re-read next run.</summary>
    [HttpPost("suggestions/{id:guid}/dismiss")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> DismissSuggestion(
        Guid id, [FromBody] DismissSuggestionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DismissReplenishmentSuggestionCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AcceptSuggestionRequest(Guid FacilityId, decimal? OverrideQuantity, string? OverrideReason);

    public sealed record DismissSuggestionRequest(string Reason);

    public sealed record UpdateParLevelRequest(decimal ReorderPoint, decimal ParQuantity, decimal? SafetyStock, string? Notes);

    public sealed record ReplenishingRequest(Guid? RequisitionId);
}
