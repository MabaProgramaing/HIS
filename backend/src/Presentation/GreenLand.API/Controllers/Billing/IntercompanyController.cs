using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Intercompany;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Transactions between group companies, their reconciliation and the consolidation worksheet (spec §49-50).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/intercompany")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class IntercompanyController(ISender sender) : ControllerBase
{
    [HttpGet("transactions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? companyId, CancellationToken cancellationToken) =>
        (await sender.Send(new ListIntercompanyTransactionsQuery(companyId), cancellationToken)).ToActionResult(this);

    [HttpPost("transactions")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateIntercompanyTransactionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("transactions/{id:guid}/post")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Post(Guid id, CancellationToken cancellationToken) =>
        (await sender.Send(new PostIntercompanyTransactionCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("transactions/{id:guid}/void")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Void(Guid id, [FromBody] VoidRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new VoidIntercompanyTransactionCommand(id, request.FiscalPeriodId, request.EntryDate), cancellationToken)).ToActionResult(this);

    [HttpPut("transactions/{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        (await sender.Send(new CancelIntercompanyTransactionCommand(id), cancellationToken)).ToActionResult(this);

    [HttpGet("reconciliation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reconciliation([FromQuery] Guid fiscalPeriodId, CancellationToken cancellationToken) =>
        (await sender.Send(new GetIntercompanyReconciliationQuery(fiscalPeriodId), cancellationToken)).ToActionResult(this);

    [HttpGet("consolidation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Consolidation([FromQuery] Guid fiscalPeriodId, CancellationToken cancellationToken) =>
        (await sender.Send(new GetConsolidationQuery(fiscalPeriodId), cancellationToken)).ToActionResult(this);

    public sealed record VoidRequest(Guid FiscalPeriodId, DateOnly EntryDate);
}
