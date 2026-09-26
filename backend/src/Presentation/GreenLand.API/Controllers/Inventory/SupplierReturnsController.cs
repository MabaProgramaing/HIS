using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Quarantine;
using GreenLand.Application.Features.Inventory.SupplierReturns;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Sends rejected, wrong, or damaged stock back to the supplier. A return is drafted first and moves
/// no stock; completing it posts the outbound ledger entries and raises the event Finance consumes to
/// raise a debit note. The link back to the goods receipt, purchase order, and lot is preserved
/// throughout, because a return is evidence in both the supplier-performance and traceability trails.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/supplier-returns")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SupplierReturnsController(ISender sender) : ControllerBase
{
    /// <summary>Lists supplier returns, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against the return number or reference number.</param>
    /// <param name="afterId">The <c>id</c> of the last return from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of returns to return (default 20).</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="supplierId">Restricts results to one supplier.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] SupplierReturnStatus? status,
        [FromQuery] Guid? supplierId,
        CancellationToken cancellationToken)
    {
        var query = new ListSupplierReturnsQuery(search, afterId, pageSize == 0 ? 20 : pageSize, status, supplierId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single supplier return by id, including its lines and source document links.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSupplierReturnByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Drafts a supplier return. No stock moves until the return is completed, so it can be prepared
    /// and checked before the goods leave. Each line names the status bucket its quantity is held in
    /// — rejected material returns out of rejected or quarantine, not out of available stock.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateSupplierReturnCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Ships the return: posts one outbound ledger entry per line, out of the status bucket that line
    /// was held in, and closes the record. Every line is checked against its bucket before any of them
    /// moves, so a return cannot half-ship. Fails if the return does not exist, is not a draft, or if
    /// any line's held quantity is short.
    /// </summary>
    [HttpPost("{id:guid}/complete")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteSupplierReturnCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Cancels a draft return that never shipped. A completed return cannot be cancelled — the stock
    /// has physically left, so correcting it means receiving it back, not erasing the record.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelSupplierReturnCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

/// <summary>
/// Stock held out of circulation by quality inspection, and the controlled path back into
/// availability (spec §21).
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/quarantine")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class QuarantineController(ISender sender) : ControllerBase
{
    /// <summary>Lists stock currently held in quarantine, and optionally rejected stock alongside it.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? warehouseId, [FromQuery] bool includeRejected, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListQuarantinedStockQuery(warehouseId, includeRejected), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Releases held stock back into availability by posting a paired status move. Separately
    /// permissioned from inspection: releasing material is the decision that undoes a quality hold.
    /// Fails if less than the requested quantity is actually held in that bucket.
    /// </summary>
    [HttpPost("release")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Release(ReleaseQuarantinedStockCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
