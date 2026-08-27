using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Cheques.Commands.BounceCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.CancelCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.ClearCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.DepositIncomingCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.IssueOutgoingCheque;
using GreenLand.Application.Features.Billing.Cheques.Commands.RecordIncomingCheque;
using GreenLand.Application.Features.Billing.Cheques.Queries.ListCheques;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Manages incoming and outgoing cheques (spec §33). Writing an outgoing cheque posts immediately;
/// an incoming cheque only reaches the GL once deposited. Clear is informational only; Bounce and
/// Cancel reverse whatever Journal Entry the cheque had already posted, if any.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/cheques")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ChequesController(ISender sender) : ControllerBase
{
    /// <summary>Lists cheques, optionally filtered to one bank account and/or direction.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? bankAccountId, [FromQuery] string? direction, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListChequesQuery(bankAccountId, direction), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Issues an outgoing cheque -- posts immediately, Dr the offset account, Cr the bank account.</summary>
    [HttpPost("outgoing")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> IssueOutgoing(IssueOutgoingChequeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Records receipt of an incoming cheque. Posts nothing yet -- see Deposit.</summary>
    [HttpPost("incoming")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordIncoming(RecordIncomingChequeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Deposits a previously-recorded incoming cheque -- the point it reaches the GL.</summary>
    [HttpPost("{id:guid}/deposit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Deposit(Guid id, [FromBody] DepositRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DepositIncomingChequeCommand(id, request.FiscalPeriodId, request.DepositDate), cancellationToken);
        return result.IsSuccess ? Ok(new { journalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record DepositRequest(Guid FiscalPeriodId, DateOnly DepositDate);

    /// <summary>Marks the bank has confirmed this cheque settled. No GL impact.</summary>
    [HttpPost("{id:guid}/clear")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Clear(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ClearChequeCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The cheque failed at the bank after posting -- reverses its Journal Entry.</summary>
    [HttpPost("{id:guid}/bounce")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Bounce(Guid id, [FromBody] BounceRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new BounceChequeCommand(id, request.FiscalPeriodId, request.BounceDate, request.Description), cancellationToken);
        return result.IsSuccess ? Ok(new { reversalJournalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record BounceRequest(Guid FiscalPeriodId, DateOnly BounceDate, string? Description);

    /// <summary>Voids the cheque before it clears. Reverses its Journal Entry only if it had already posted.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelChequeCommand(id, request.FiscalPeriodId, request.CancelDate, request.Description), cancellationToken);
        return result.IsSuccess ? Ok(new { reversalJournalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record CancelRequest(Guid? FiscalPeriodId, DateOnly? CancelDate, string? Description);
}
