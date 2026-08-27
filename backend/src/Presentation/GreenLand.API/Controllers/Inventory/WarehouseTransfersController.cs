using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.VoidWarehouseTransfer;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.GetWarehouseTransferById;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.ListWarehouseTransfers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Warehouse-to-warehouse stock transfers. A transfer posts atomically -- both the TransferOut and
/// TransferIn ledger legs commit together, so there is no in-transit intermediate state and no
/// separate submit/approve step; creating a transfer is the only lifecycle action this phase
/// supports.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/warehouse-transfers")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class WarehouseTransfersController(ISender sender) : ControllerBase
{
    /// <summary>Lists warehouse transfers, optionally filtered by warehouse (as either source or destination) or number search, using cursor pagination.</summary>
    /// <param name="warehouseId">Filters to transfers where this warehouse is the source or the destination.</param>
    /// <param name="search">Case-insensitive substring match against the transfer number.</param>
    /// <param name="afterId">The <c>id</c> of the last transfer from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of transfers to return (default 20).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? warehouseId,
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListWarehouseTransfersQuery(warehouseId, search, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single warehouse transfer by id, including its lines.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWarehouseTransferByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Creates and immediately posts a warehouse transfer: validates every line's requested quantity
    /// against the source warehouse's on-hand balance (aggregating every shortfall into one error if
    /// any line is short), then posts a matched TransferOut/TransferIn ledger pair per line. Fails if
    /// the source and destination warehouses are the same, either warehouse or any referenced item
    /// does not exist, or the source warehouse has insufficient stock for one or more lines.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateWarehouseTransferCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Voids a Completed warehouse transfer by posting the inverse TransferOut/TransferIn ledger
    /// pair per line -- moving stock back from the destination to the source -- and marking the
    /// transfer Voided. This does not delete the transfer or edit its lines; use it, then re-enter a
    /// corrected transfer, when stock was moved to the wrong warehouse. Fails if the transfer does
    /// not exist, is already voided, or reversing it would drive any item's on-hand balance negative
    /// at the destination (e.g. some of the transferred stock was already issued elsewhere).
    /// </summary>
    [HttpPost("{id:guid}/void")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Void(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VoidWarehouseTransferCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
