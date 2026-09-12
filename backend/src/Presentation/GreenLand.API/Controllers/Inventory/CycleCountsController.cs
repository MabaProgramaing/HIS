using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CancelCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CompleteCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.RecordCycleCountLines;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.SeedCycleCountFromRfidReads;
using GreenLand.Application.Features.Inventory.CycleCounts.Commands.StartCycleCount;
using GreenLand.Application.Features.Inventory.CycleCounts.Queries.GetCycleCountById;
using GreenLand.Application.Features.Inventory.CycleCounts.Queries.ListCycleCounts;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Physical stock count workflow: Planned -&gt; InProgress -&gt; Completed (or Cancelled from either of
/// the first two states). Completing a count auto-generates PositiveAdjustment/NegativeAdjustment
/// ledger transactions for every line whose counted quantity differs from its expected snapshot;
/// lines with no variance produce no transaction.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/cycle-counts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CycleCountsController(ISender sender) : ControllerBase
{
    /// <summary>Lists cycle counts, optionally filtered by warehouse, status, or number search, using cursor pagination.</summary>
    /// <param name="warehouseId">Filters to cycle counts for this warehouse.</param>
    /// <param name="status">Filters to cycle counts in this status.</param>
    /// <param name="search">Case-insensitive substring match against the cycle count number.</param>
    /// <param name="afterId">The <c>id</c> of the last cycle count from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of cycle counts to return (default 20).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? warehouseId,
        [FromQuery] CycleCountStatus? status,
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListCycleCountsQuery(warehouseId, status, search, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets a single cycle count by id, including its lines.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCycleCountByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Creates a Planned cycle count and snapshots each line's expected quantity from the current
    /// ledger balance. When no item ids are given, defaults to every item with a non-zero on-hand
    /// balance in the warehouse.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateCycleCountCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>Starts a planned cycle count, moving it to InProgress.</summary>
    [HttpPost("{id:guid}/start")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Start(Guid id, [FromBody] StartCycleCountRequest? request, CancellationToken cancellationToken)
    {
        var command = new StartCycleCountCommand(id, request?.ResnapshotExpectedQuantities ?? false);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records counted quantities for one or more lines of an in-progress cycle count (the count-sheet data entry step).</summary>
    [HttpPut("{id:guid}/lines")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RecordLines(Guid id, [FromBody] RecordCycleCountLinesBody body, CancellationToken cancellationToken)
    {
        var command = new RecordCycleCountLinesCommand(id, body.Lines);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Seeds an in-progress cycle count from the RFID reads taken at a location (or anywhere in the
    /// count's warehouse) inside a time window: every bound tag seen counts as one unit of what it is
    /// bound to, recorded as the line's counted quantity, and tags that could not be counted come back
    /// as exceptions. Idempotent for the same window.
    /// </summary>
    [HttpPost("{id:guid}/seed-from-rfid")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SeedFromRfid(Guid id, [FromBody] SeedCycleCountFromRfidReadsBody body, CancellationToken cancellationToken)
    {
        var command = new SeedCycleCountFromRfidReadsCommand(id, body.LocationId, body.From, body.To);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Completes an in-progress cycle count. Fails with 400 if any line still has no counted
    /// quantity. For every line whose counted quantity differs from its expected snapshot, posts a
    /// PositiveAdjustment/NegativeAdjustment ledger transaction tagged back to this cycle count.
    /// </summary>
    [HttpPost("{id:guid}/complete")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteCycleCountCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Cancels a planned or in-progress cycle count. No ledger impact.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelCycleCountCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record StartCycleCountRequest(bool ResnapshotExpectedQuantities);

public sealed record RecordCycleCountLinesBody(IReadOnlyList<RecordCycleCountLineInput> Lines);

public sealed record SeedCycleCountFromRfidReadsBody(Guid? LocationId, DateTimeOffset From, DateTimeOffset To);
