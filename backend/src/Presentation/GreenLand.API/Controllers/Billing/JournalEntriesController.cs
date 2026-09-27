using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.ApproveJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CancelJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.PostJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.ReverseJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.SubmitJournalEntryForApproval;
using GreenLand.Application.Features.Billing.JournalEntries.Queries.GetJournalEntryById;
using GreenLand.Application.Features.Billing.JournalEntries.Queries.ListJournalEntries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The General Ledger's posting engine. A Journal Entry moves Draft -> PendingApproval -> Approved
/// -> Posted; once Posted it is financially immutable (spec §157) -- corrections go through
/// <see cref="Reverse"/>, never an edit of this one. Every line must target an active posting
/// account; a non-base-currency line additionally needs an <see cref="ExchangeRatesController"/>
/// rate effective on or before the entry date (spec §45).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/journal-entries")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class JournalEntriesController(ISender sender) : ControllerBase
{
    /// <summary>Lists journal entries, optionally filtered to one fiscal period.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? fiscalPeriodId, [FromQuery] Guid? branchId, [FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListJournalEntriesQuery(fiscalPeriodId) { BranchId = branchId, CompanyId = companyId }, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single journal entry with its lines.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetJournalEntryByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Creates a new Draft journal entry with its lines. Not required to balance yet -- see
    /// <see cref="SubmitForApproval"/>.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateJournalEntryCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Submits a Draft entry for approval. Requires the lines to already balance in base currency.</summary>
    [HttpPut("{id:guid}/submit")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SubmitForApproval(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitJournalEntryForApprovalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Approves a PendingApproval entry. The checker side of maker-checker (spec §58).</summary>
    [HttpPut("{id:guid}/approve")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveJournalEntryCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Posts an Approved entry. Rejected if its fiscal period can no longer accept postings.</summary>
    [HttpPut("{id:guid}/post")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Post(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PostJournalEntryCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Cancels a Draft or PendingApproval entry. A Posted entry must be reversed instead.</summary>
    [HttpPut("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelJournalEntryCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Reverses a Posted entry: creates and immediately posts a new entry with debit/credit
    /// swapped (spec §158), and marks this one Reversed. The original's data is never touched.</summary>
    [HttpPost("{id:guid}/reverse")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reverse(Guid id, [FromBody] ReverseJournalEntryRequest request, CancellationToken cancellationToken)
    {
        var command = new ReverseJournalEntryCommand(id, request.FiscalPeriodId, request.EntryDate, request.Description);
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record ReverseJournalEntryRequest(Guid FiscalPeriodId, DateOnly EntryDate, string? Description);
}
