using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Accruals.Commands.CreateAccrual;
using GreenLand.Application.Features.Billing.Accruals.Commands.ReverseAccrual;
using GreenLand.Application.Features.Billing.Accruals.Queries.ListAccruals;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records Expense/Revenue accrued before the real invoice arrives (spec §118). Creating an accrual
/// posts its own Journal Entry immediately -- recording it is itself the source financial event, the
/// same as a Bank Deposit or a Depreciation run. Reversing it (once the real invoice arrives) reuses
/// the same reversal mechanics <see cref="JournalEntriesController.Reverse"/> already uses.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/accruals")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class AccrualsController(ISender sender) : ControllerBase
{
    /// <summary>Lists accruals, optionally filtered to one status.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAccrualsQuery(status), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records an Expense or Revenue accrual and posts its Journal Entry immediately.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateAccrualCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>Reverses a Posted accrual once the real invoice actually arrives.</summary>
    [HttpPost("{id:guid}/reverse")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reverse(Guid id, [FromBody] ReverseAccrualRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReverseAccrualCommand(id, request.FiscalPeriodId, request.EntryDate, request.Description), cancellationToken);
        return result.IsSuccess ? Ok(new { reversalJournalEntryId = result.Value }) : result.ToActionResult(this);
    }

    public sealed record ReverseAccrualRequest(Guid FiscalPeriodId, DateOnly EntryDate, string? Description);
}
