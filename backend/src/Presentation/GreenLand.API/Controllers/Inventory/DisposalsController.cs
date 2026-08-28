using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Disposals;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Waste and disposal (spec §21.2, §34). Destroying stock is the one movement with no reversing
/// entry — once goods are incinerated there is nothing to put back — so the authorization comes
/// before the ledger write, never after. A request is raised, approved (inline or through the
/// <c>inventory-disposal-approval</c> workflow), and only then can the destruction be recorded, which
/// is what posts the DisposalOut entry.
///
/// The four verbs carry four permissions on purpose: the person who wants stock gone, the person who
/// agrees it should go, and the person who confirms it did should not have to be the same person.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/disposals")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class DisposalsController(ISender sender) : ControllerBase
{
    /// <summary>Lists disposal requests, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against disposal number or destruction certificate reference.</param>
    /// <param name="afterId">The <c>id</c> of the last request from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of requests to return (default 20).</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="reason">Restricts results to one disposal reason.</param>
    /// <param name="warehouseId">Restricts results to one warehouse.</param>
    /// <param name="itemId">Restricts results to one item.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] DisposalRequestStatus? status,
        [FromQuery] DisposalReason? reason,
        [FromQuery] Guid? warehouseId,
        [FromQuery] Guid? itemId,
        CancellationToken cancellationToken)
    {
        var query = new ListDisposalRequestsQuery(
            search, afterId, pageSize == 0 ? 20 : pageSize, status, reason, warehouseId, itemId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one disposal request, including its approval trail and destruction evidence.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDisposalRequestByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Raises a request to destroy stock. Nothing leaves the balance here. The quantity is checked
    /// against what the warehouse actually holds in the stated status, so a request cannot be raised
    /// for stock that is not there.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateDisposalRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Submits a draft request for approval, starting the workflow instance if one is configured.</summary>
    [HttpPost("{id:guid}/submit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitDisposalRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Authorizes the destruction. This does not destroy anything or move any stock — it only permits
    /// the destruction to be recorded, which is a separate call.
    /// </summary>
    [HttpPost("{id:guid}/approve")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveDisposalRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Refuses the destruction. The stock stays where it is, in whatever status it was in.</summary>
    [HttpPost("{id:guid}/reject")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Reject(Guid id, RejectDisposalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectDisposalRequestCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records that the goods were physically destroyed, posting the DisposalOut entry and capturing
    /// the destruction evidence. Only runs from an approved request, and re-checks the stock is still
    /// there — an approval can sit for days, and what was approved may since have moved.
    /// </summary>
    [HttpPost("{id:guid}/dispose")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Dispose(Guid id, RecordDisposalRequest request, CancellationToken cancellationToken)
    {
        var command = new RecordDisposalCommand(id, request.WitnessedByUserId, request.DestructionCertificateReference);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Withdraws a request before the goods are destroyed. A disposed request cannot be cancelled.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelDisposalRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record RejectDisposalRequest(string? Reason);

    public sealed record RecordDisposalRequest(Guid? WitnessedByUserId, string? DestructionCertificateReference);
}
