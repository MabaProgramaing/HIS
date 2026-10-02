using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.BankReconciliations.Commands.AddBankStatementLine;
using GreenLand.Application.Features.Billing.BankReconciliations.Commands.CompleteBankReconciliation;
using GreenLand.Application.Features.Billing.BankReconciliations.Commands.CreateBankReconciliation;
using GreenLand.Application.Features.Billing.BankReconciliations.Commands.ImportBankStatementLines;
using GreenLand.Application.Features.Billing.BankReconciliations.Commands.MatchBankStatementLine;
using GreenLand.Application.Features.Billing.BankReconciliations.Commands.UnmatchBankStatementLine;
using GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankReconciliation;
using GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankUnreconciledSummary;
using GreenLand.Application.Features.Billing.BankReconciliations.Queries.ListBankReconciliations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Reconciles a bank account's own transaction history against a real, manually-entered bank
/// statement (spec §34 Bank Reconciliation). A statement line can be matched to one or more
/// bank transactions whose combined signed amount equals the line's own amount.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/bank-reconciliations")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class BankReconciliationsController(ISender sender) : ControllerBase
{
    /// <summary>Lists reconciliation sessions for one bank account, newest statement first.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid bankAccountId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListBankReconciliationsQuery(bankAccountId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Spec §115's "Bank unreconciled" figure: across every bank account, right now -- not
    /// tied to any one specific reconciliation session's own statement date.</summary>
    [HttpGet("unreconciled-summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> UnreconciledSummary(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetBankUnreconciledSummaryQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one reconciliation session with its statement lines, outstanding (unmatched)
    /// transactions, and the computed book/adjusted-bank balances and difference.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetBankReconciliationQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Starts a new reconciliation session for a bank account as of a statement date.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateBankReconciliationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Adds one manually-entered line from the real bank statement.</summary>
    [HttpPost("{id:guid}/statement-lines")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> AddStatementLine(Guid id, [FromBody] AddBankStatementLineRequest request, CancellationToken cancellationToken)
    {
        var command = new AddBankStatementLineCommand(id, request.TransactionDate, request.Description, request.Amount, request.ReferenceNumber);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record AddBankStatementLineRequest(DateOnly TransactionDate, string? Description, decimal Amount, string? ReferenceNumber);

    /// <summary>Bulk-imports statement lines from a CSV file's raw text content (spec §35).</summary>
    [HttpPost("{id:guid}/statement-lines/import")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ImportStatementLines(Guid id, [FromBody] ImportBankStatementLinesRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ImportBankStatementLinesCommand(id, request.Content, request.Format ?? "CSV"), cancellationToken);
        return result.IsSuccess ? Ok(new { imported = result.Value }) : result.ToActionResult(this);
    }

    /// <param name="Format">"CSV" (default) or "Excel".</param>
    public sealed record ImportBankStatementLinesRequest(string Content, string? Format = null);

    /// <summary>Links a statement line to the matching bank transaction.</summary>
    [HttpPost("{id:guid}/statement-lines/{lineId:guid}/match")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Match(Guid id, Guid lineId, [FromBody] MatchBankStatementLineRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MatchBankStatementLineCommand(id, lineId, request.BankTransactionIds), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record MatchBankStatementLineRequest(IReadOnlyList<Guid> BankTransactionIds);

    /// <summary>Undoes a match, leaving both the statement line and the transaction unmatched again.</summary>
    [HttpPost("{id:guid}/statement-lines/{lineId:guid}/unmatch")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Unmatch(Guid id, Guid lineId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UnmatchBankStatementLineCommand(id, lineId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Marks the session complete. Allowed even with unmatched lines still outstanding.</summary>
    [HttpPost("{id:guid}/complete")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteBankReconciliationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
