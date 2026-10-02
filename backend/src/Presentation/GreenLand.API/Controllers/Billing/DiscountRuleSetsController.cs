using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Discounts.Commands.AddDiscountRule;
using GreenLand.Application.Features.Billing.Discounts.Commands.CreateDiscountRuleSet;
using GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountRuleSetActive;
using GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountRuleSets;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages discount rule sets -- named discount programs and their ordered rules (spec §42 Discount
/// Engine). Rules are append-only and a set is never hard-deleted; to change a discount, deactivate the
/// set with <see cref="SetActive"/> and create a new one.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/discount-rule-sets")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class DiscountRuleSetsController(ISender sender) : ControllerBase
{
    /// <summary>Lists rule sets. With <paramref name="applicableOn"/> and a party, only those that could
    /// discount that invoice -- what an invoice's discount picker offers.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] bool includeInactive,
        [FromQuery] DiscountDirection? direction,
        [FromQuery] string? search,
        [FromQuery] DateOnly? applicableOn,
        [FromQuery] Guid? customerId,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? contractId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ListDiscountRuleSetsQuery(includeInactive, direction, search, applicableOn, customerId, supplierId, contractId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new, empty rule set. Add its rules afterward.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateDiscountRuleSetCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Appends a rule to the set.</summary>
    [HttpPost("{id:guid}/rules")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddRule(Guid id, [FromBody] AddRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddDiscountRuleCommand(
                id, request.Stage, request.ValueType, request.Value, request.ItemId, request.ItemCategoryId,
                request.MinimumQuantity, request.MinimumAmount),
            cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Activates or deactivates a rule set.</summary>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetDiscountRuleSetActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AddRuleRequest(
        DiscountStage Stage,
        InvoiceDiscountType ValueType,
        decimal Value,
        Guid? ItemId,
        Guid? ItemCategoryId,
        decimal MinimumQuantity,
        decimal MinimumAmount);

    public sealed record SetActiveRequest(bool IsActive);
}
