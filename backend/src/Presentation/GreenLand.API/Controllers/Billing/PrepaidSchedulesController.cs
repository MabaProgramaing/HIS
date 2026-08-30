using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.CreatePrepaidSchedule;
using GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.RecognizePrepaidScheduleLine;
using GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.GetPrepaidSchedule;
using GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.ListPrepaidSchedules;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Distributes a lump-sum Prepaid Expense or Deferred Revenue across future fiscal periods via a
/// schedule of lines (spec §119 Prepayments, §120's own "$12,000 / 12 Months / $1,000/Month"
/// example). Creating a schedule posts nothing -- recognizing one of its lines is what posts that
/// period's real Journal Entry, the same split <see cref="FixedAssetsController"/>'s own
/// registration-vs-<c>RunDepreciation</c> already has.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/prepaid-schedules")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PrepaidSchedulesController(ISender sender) : ControllerBase
{
    /// <summary>Lists prepaid/deferred-revenue schedules with their recognition progress.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPrepaidSchedulesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one schedule with every line and its recognition status.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPrepaidScheduleQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Defines a new schedule with every line up front. Posts nothing yet.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreatePrepaidScheduleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Recognizes one schedule line -- posts that period's real Journal Entry immediately.</summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/recognize")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecognizeLine(Guid id, Guid lineId, [FromBody] RecognizeLineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecognizePrepaidScheduleLineCommand(id, lineId, request.EntryDate), cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record RecognizeLineRequest(DateOnly EntryDate);
}
