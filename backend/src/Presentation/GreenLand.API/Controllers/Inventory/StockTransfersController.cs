using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.StockTransfers;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Multi-step inter-warehouse transfers. Distinct from the one-step quick transfer at
/// <c>/inventory/warehouse-transfers</c>, which stays for same-site moves where stock never
/// meaningfully leaves anyone's custody. Here, stock that has been dispatched but not yet received is
/// in transit — available to neither store — so it cannot be issued twice or vanish unnoticed, and
/// the person who confirms arrival must not be the one who sent it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/stock-transfers")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class StockTransfersController(ISender sender) : ControllerBase
{
    /// <summary>Lists multi-step transfers, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against transfer number or reference.</param>
    /// <param name="afterId">The <c>id</c> of the last transfer from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of transfers to return (default 20).</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="withDiscrepanciesOnly">When true, returns only transfers where dispatched and received disagree.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] StockTransferStatus? status,
        [FromQuery] bool? withDiscrepanciesOnly,
        CancellationToken cancellationToken)
    {
        var query = new ListStockTransfersQuery(search, afterId, pageSize == 0 ? 20 : pageSize, status, withDiscrepanciesOnly);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one transfer, including dispatched, received, and variance quantities per line.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStockTransferByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Drafts a transfer, submitting it immediately unless asked to leave it as a draft. Nothing moves
    /// here — the stock leaves on dispatch and arrives on receipt.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateStockTransferCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Records an approval decision. Idempotent against an already-decided transfer.</summary>
    [HttpPost("{id:guid}/approve")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Approve(Guid id, ApprovalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveStockTransferCommand(id, request.Approved), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ApprovalRequest(bool Approved);

    /// <summary>
    /// Sends the stock: it leaves the source's available balance and enters in-transit at the
    /// destination, belonging to neither store's usable stock. Dispatching less than a line's quantity
    /// is allowed and leaves the remainder for a later run. Every line is verified before any of them
    /// moves, so a dispatch cannot half-post.
    /// </summary>
    [HttpPost("{id:guid}/dispatch")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Dispatch(Guid id, DispatchRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DispatchStockTransferCommand(id, request.Lines), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record DispatchRequest(IReadOnlyList<DispatchLineInput> Lines);

    /// <summary>
    /// The destination counts what arrived. Received quantity becomes available there; anything
    /// dispatched but not received stays in transit as a recorded variance for someone to account for,
    /// rather than being written off silently. The receiver must not be the person who dispatched it.
    /// </summary>
    [HttpPost("{id:guid}/receive")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Receive(Guid id, ReceiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReceiveStockTransferCommand(id, request.Lines), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ReceiveRequest(IReadOnlyList<ReceiveLineInput> Lines);

    /// <summary>
    /// Settles a variance on one line. Accepting a shortage, writing it off, or returning it to source
    /// clears the stranded in-transit quantity, so the destination stops showing stock it does not
    /// have; "found in transit" and "under investigation" leave it in place, because the goods may
    /// still turn up.
    /// </summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/resolve-discrepancy")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ResolveDiscrepancy(
        Guid id, Guid lineId, ResolveDiscrepancyRequest request, CancellationToken cancellationToken)
    {
        var command = new ResolveTransferDiscrepancyCommand(id, lineId, request.Resolution, request.Note);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ResolveDiscrepancyRequest(TransferDiscrepancyResolution Resolution, string? Note);

    /// <summary>
    /// Closes the transfer. An unresolved discrepancy blocks closure — the whole reason the variance
    /// was recorded is that somebody has to account for it.
    /// </summary>
    [HttpPost("{id:guid}/close")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseStockTransferCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
