using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.PeriodClosing.Commands.CompleteChecklistItem;
using GreenLand.Application.Features.Billing.PeriodClosing.Commands.CreatePeriodClosingChecklist;
using GreenLand.Application.Features.Billing.PeriodClosing.Commands.ReopenChecklistItem;
using GreenLand.Application.Features.Billing.PeriodClosing.Queries.GetPeriodClosingChecklist;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// One fiscal period's own month-end close checklist (spec §116): twelve fixed tasks, each a
/// pointer to a screen this codebase already built (Bank Reconciliation, AR/AP Aging, Run
/// Depreciation, Currency Revaluation, Tax Summary, Trial Balance, ...). This controller only
/// tracks that a person went and did each one -- it performs none of them itself.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/period-closing-checklists")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PeriodClosingChecklistsController(ISender sender) : ControllerBase
{
    /// <summary>Gets the fiscal period's own checklist. 404 until one has been created for it.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Get([FromQuery] Guid fiscalPeriodId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPeriodClosingChecklistQuery(fiscalPeriodId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Seeds a fiscal period's checklist with all twelve fixed tasks. One per period.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePeriodClosingChecklistCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Checks off one task. Period Close is refused until every other task is already checked.</summary>
    [HttpPut("{id:guid}/items/{taskType}/complete")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CompleteItem(Guid id, PeriodClosingTaskType taskType, [FromBody] CompleteItemRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteChecklistItemCommand(id, taskType, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Unchecks a mistakenly-completed task.</summary>
    [HttpPut("{id:guid}/items/{taskType}/reopen")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ReopenItem(Guid id, PeriodClosingTaskType taskType, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReopenChecklistItemCommand(id, taskType), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record CompleteItemRequest(string? Notes);
}
