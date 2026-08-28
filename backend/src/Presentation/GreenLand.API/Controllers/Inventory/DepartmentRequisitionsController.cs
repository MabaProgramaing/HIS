using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.DepartmentRequisitions;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// A department asking a supplying store for stock it already holds. The document runs from request
/// through picking to confirmed receipt because custody matters: stock that has left the main store
/// but not yet been confirmed by the ward is neither store's available stock. Partial fulfilment is
/// first-class — the shortfall stays visible as a backorder rather than vanishing when the
/// requisition closes.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/department-requisitions")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class DepartmentRequisitionsController(ISender sender) : ControllerBase
{
    /// <summary>Lists requisitions, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against the requisition number.</param>
    /// <param name="afterId">The <c>id</c> of the last requisition from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of requisitions to return (default 20).</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="supplyingWarehouseId">Restricts results to requests one store is being asked to fill.</param>
    /// <param name="requestingWarehouseId">Restricts results to one department's own requests.</param>
    /// <param name="backorderedOnly">When true, returns only requisitions with quantity still outstanding.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] DepartmentRequisitionStatus? status,
        [FromQuery] Guid? supplyingWarehouseId,
        [FromQuery] Guid? requestingWarehouseId,
        [FromQuery] bool? backorderedOnly,
        CancellationToken cancellationToken)
    {
        var query = new ListDepartmentRequisitionsQuery(
            search, afterId, pageSize == 0 ? 20 : pageSize, status, supplyingWarehouseId, requestingWarehouseId, backorderedOnly);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Gets a requisition by id, including per-line availability at the supplying store so the
    /// requester can see what can actually be covered right now.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDepartmentRequisitionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Raises a requisition, submitting it immediately unless asked to leave it as a draft. Submitting
    /// starts the approval workflow where one is configured; where none is, the requisition waits for
    /// inline approval instead.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateDepartmentRequisitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Submits a draft requisition for approval.</summary>
    [HttpPost("{id:guid}/submit")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitDepartmentRequisitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records an approval decision inline. Idempotent against an already-decided requisition, since
    /// the workflow platform may redeliver the same outcome.
    /// </summary>
    [HttpPost("{id:guid}/approve")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Approve(Guid id, ApprovalRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveDepartmentRequisitionCommand(id, request.Approved), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ApprovalRequest(bool Approved);

    /// <summary>
    /// Writes off outstanding quantity the supplying store will not send, with a reason. This is how a
    /// backorder is closed honestly rather than being silently dropped when the requisition closes.
    /// </summary>
    [HttpPost("{id:guid}/lines/{lineId:guid}/unfulfilled")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordUnfulfilled(
        Guid id, Guid lineId, UnfulfilledRequest request, CancellationToken cancellationToken)
    {
        var command = new RecordUnfulfilledQuantityCommand(id, lineId, request.Quantity, request.Reason);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UnfulfilledRequest(decimal Quantity, string Reason);

    /// <summary>
    /// The department confirms the goods arrived, moving them out of in-transit and into its own
    /// available stock. Until this happens the quantity belongs to nobody's available balance, which
    /// is what prevents it being issued twice.
    /// </summary>
    [HttpPost("{id:guid}/confirm-receipt")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> ConfirmReceipt(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ConfirmRequisitionReceiptCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Closes the requisition. One with quantity still outstanding can only be closed with an
    /// explanation, so a department that never got what it asked for leaves a record saying so.
    /// </summary>
    [HttpPost("{id:guid}/close")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Close(Guid id, CloseRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseDepartmentRequisitionCommand(id, request.Explanation), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record CloseRequest(string? Explanation);

    /// <summary>Cancels a requisition that has not yet been picked.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelDepartmentRequisitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
