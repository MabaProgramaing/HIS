using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Picking;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Configures which batch leaves the shelf first, and how much shelf life it must have left. Scope is
/// hierarchical rather than global — a hospital runs first-expired-first-out on pharmaceuticals and
/// first-in-first-out on consumables, and a slow-turnover satellite store may need a longer minimum
/// shelf life than the main pharmacy. The most specific matching policy wins; with none configured,
/// the system falls back to first-expired-first-out with no minimum.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/picking-policies")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PickingPoliciesController(ISender sender) : ControllerBase
{
    /// <summary>Lists policies, most specific first — the order they are actually applied in.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPickingStrategyPoliciesQuery(includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Creates a policy. Fails if an active policy already covers exactly this scope — two policies
    /// with identical scope would make the winner arbitrary, and picking strategy is not something to
    /// leave to insertion order.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePickingStrategyPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(List), new { version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Updates a policy's strategy and shelf-life rules. Scope is fixed at creation.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, UpdatePolicyRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdatePickingStrategyPolicyCommand(
            id, request.Strategy, request.MinimumShelfLifeDays, request.BlockBelowMinimumShelfLife, request.Notes);

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UpdatePolicyRequest(
        GreenLand.Domain.Entities.Inventory.PickingStrategy Strategy,
        int? MinimumShelfLifeDays,
        bool BlockBelowMinimumShelfLife,
        string? Notes);

    /// <summary>
    /// Retires a policy. Deactivates rather than deletes: a policy that governed how stock was picked
    /// last month is part of the explanation for why a particular batch went out.
    /// </summary>
    [HttpPost("{id:guid}/deactivate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivatePickingStrategyPolicyCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// What the system would propose for this item and quantity right now: the eligible batches in
    /// pick order, plus the ones that exist but must not be used and why. Ineligible batches are
    /// returned deliberately — a picker facing an empty suggestion needs to see that the stock is
    /// quarantined or short-dated rather than concluding the shelf is bare.
    /// </summary>
    [HttpGet("suggest")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Suggest(
        [FromQuery] Guid itemId,
        [FromQuery] Guid warehouseId,
        [FromQuery] decimal quantity,
        [FromQuery] int? minimumShelfLifeDays,
        CancellationToken cancellationToken)
    {
        var query = new SuggestPickLotsQuery(itemId, warehouseId, quantity, minimumShelfLifeDays);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
