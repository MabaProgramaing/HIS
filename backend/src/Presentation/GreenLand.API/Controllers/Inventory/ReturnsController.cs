using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Returns;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Stock coming back — from a department, a patient, a pharmacy, or a mis-keyed transfer. Every type
/// is recorded the same way: an explicit inbound ledger entry that reverses the business effect
/// <em>without erasing the original issue</em>. The original movement stays exactly as posted, so an
/// auditor sees that stock went out and later came back rather than that it never left.
///
/// Whether returned goods become usable again is a separate decision from the return itself, which is
/// why disposition is its own field and posting is its own permission.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/returns")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ReturnsController(ISender sender) : ControllerBase
{
    /// <summary>Lists returns, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against return number or source document reference.</param>
    /// <param name="afterId">The <c>id</c> of the last return from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of returns to return (default 20).</param>
    /// <param name="returnType">Restricts results to one return type.</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="itemId">Restricts results to one item.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] ReturnType? returnType,
        [FromQuery] ReturnTransactionStatus? status,
        [FromQuery] Guid? itemId,
        CancellationToken cancellationToken)
    {
        var query = new ListReturnsQuery(search, afterId, pageSize == 0 ? 20 : pageSize, returnType, status, itemId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one return, including its source document link and the ledger entry it posted.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetReturnByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Raises a return. Nothing moves until it is posted, so a return can be recorded at hand-over and
    /// settled once someone has actually looked at the goods. Disposition defaults from the condition,
    /// conservatively — only sealed stock is presumed usable, and asking to return anything else
    /// straight to available is refused.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateReturnCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Posts the return to the ledger, landing the quantity in the status its disposition dictates.
    /// Separately permissioned from raising the return: recording that goods came back and deciding
    /// they may be used again are different calls, and the second puts stock back in front of a patient.
    /// </summary>
    [HttpPost("{id:guid}/post")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Post(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PostReturnCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Cancels a return that was never posted. A posted return cannot be cancelled — the stock has
    /// physically moved, so undoing it means another movement, not deleting this record.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelReturnCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
