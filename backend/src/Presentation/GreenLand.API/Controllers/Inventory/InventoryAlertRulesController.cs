using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Alerting;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Who is told when an inventory event happens. The events were detected, enveloped and delivered
/// long before anything could say to whom; these are the statements that make an alert reach a role.
/// A rule with no facility applies wherever a facility has none of its own.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/alert-rules")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InventoryAlertRulesController(ISender sender) : ControllerBase
{
    /// <summary>The rules a caller may see: their own facility's and the group-wide ones, or all of them.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? eventType, [FromQuery] bool includeInactive = true, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListAlertRulesQuery(eventType, includeInactive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The alertable events, the roles a rule can name and the facilities it can be narrowed to.</summary>
    [HttpGet("catalog")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Catalog(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAlertRuleCatalogQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a rule. The same role for the same event and facility twice is a 409.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateAlertRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateAlertRuleCommand(request.EventType, request.RecipientRoleId, request.FacilityId), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(List), new { version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Switches a rule off (or back on) without losing it.</summary>
    [HttpPost("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetAlertRuleActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteAlertRuleCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record CreateAlertRuleRequest(string EventType, Guid RecipientRoleId, Guid? FacilityId);

    public sealed record SetActiveRequest(bool IsActive);
}
