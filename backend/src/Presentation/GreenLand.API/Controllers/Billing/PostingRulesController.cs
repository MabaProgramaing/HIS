using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.PostingRules.Commands.CreatePostingRule;
using GreenLand.Application.Features.Billing.PostingRules.Commands.SetPostingRuleActive;
using GreenLand.Application.Features.Billing.PostingRules.Commands.UpdatePostingRule;
using GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRuleEvents;
using GreenLand.Application.Features.Billing.PostingRules.Queries.ListPostingRules;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Configures which GL accounts a business event posts to (spec §83 Accounting Rules Engine), so a
/// command handler resolves them instead of every caller specifying every account every time. A
/// caller may still override either side explicitly per transaction -- the rule is only consulted
/// when an account is left unspecified.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/posting-rules")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PostingRulesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await sender.Send(new ListPostingRulesQuery(), cancellationToken)).ToActionResult(this);

    [HttpGet("event-types")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> EventTypes(CancellationToken cancellationToken) =>
        (await sender.Send(new ListPostingRuleEventsQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Configures the mapping for an event that has none yet. Update it afterward instead of creating another.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePostingRuleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePostingRuleRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new UpdatePostingRuleCommand(id, request.DebitAccountId, request.CreditAccountId, request.TaxAccountId), cancellationToken))
        .ToActionResult(this);

    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetPostingRuleActiveCommand(id, request.IsActive), cancellationToken)).ToActionResult(this);

    public sealed record UpdatePostingRuleRequest(Guid? DebitAccountId, Guid? CreditAccountId, Guid? TaxAccountId);

    public sealed record SetActiveRequest(bool IsActive);
}
