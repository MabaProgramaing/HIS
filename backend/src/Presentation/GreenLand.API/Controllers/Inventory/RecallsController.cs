using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Recalls;
using GreenLand.Application.Features.Inventory.Recalls.Queries.GetRecallSummary;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Product recalls (spec §21.3, §29).
///
/// A recall asks two questions, and only one of them is about stock. <em>What is still on the
/// shelf?</em> is answered by activation, which flags the affected batches and moves their available
/// quantity into RecallHold. <em>Which patients already received it?</em> is answered by the impact
/// report, read from the consumption records — and no amount of stock blocking helps a patient who was
/// dosed last week, which is why that report exists as a first-class endpoint rather than a footnote.
///
/// Blocking is reversible: manufacturers withdraw notices, and recalled stock is held, never destroyed.
/// Destroying it is a disposal, with its own approval.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/recalls")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class RecallsController(ISender sender) : ControllerBase
{
    /// <summary>Lists recalls, newest first, using cursor pagination.</summary>
    /// <param name="search">Case-insensitive substring match against recall number or external reference.</param>
    /// <param name="afterId">The <c>id</c> of the last recall from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of recalls to return (default 20).</param>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    /// <param name="classification">Restricts results to one severity classification.</param>
    /// <param name="itemId">Restricts results to one item.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        [FromQuery] ProductRecallStatus? status,
        [FromQuery] RecallClassification? classification,
        [FromQuery] Guid? itemId,
        CancellationToken cancellationToken)
    {
        var query = new ListProductRecallsQuery(
            search, afterId, pageSize == 0 ? 20 : pageSize, status, classification, itemId);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one recall.</summary>
    /// <summary>The list header's totals over every recall the same filters match, not only the page on screen.</summary>
    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(
        [FromQuery] string? search,
        [FromQuery] ProductRecallStatus? status,
        [FromQuery] RecallClassification? classification,
        [FromQuery] Guid? itemId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRecallSummaryQuery(search, status, classification, itemId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetProductRecallByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The impact report: which batches were blocked, and which patients already received them.
    /// Patient rows carry identifiers only — no names and no clinical content (spec §41).
    /// </summary>
    [HttpGet("{id:guid}/impact")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetImpact(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRecallImpactQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records a recall notice. Blocks nothing — activation does — so a notice can be logged the moment
    /// it arrives and acted on once someone has confirmed it applies to stock held here.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateProductRecallCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    /// <summary>
    /// Activates the recall and sweeps the affected batches off the shelf. Pass the specific lot ids
    /// when the notice names batches; omit them when it names none, and every lot of the item is caught.
    /// </summary>
    [HttpPost("{id:guid}/activate")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Activate(Guid id, ActivateRecallRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateProductRecallCommand(id, request.StockLotIds), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Closes a recall that has run its course. Does not release the held stock: closing means every
    /// affected unit was accounted for, not that the batch became usable again.
    /// </summary>
    [HttpPost("{id:guid}/close")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Close(Guid id, CloseRecallRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CloseProductRecallCommand(id, request.ClosureNote), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Withdraws the recall and returns the held stock to available. For a notice that was retracted or
    /// that turned out not to apply here — the stock was only ever held, so nothing needs recreating.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelProductRecallCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record ActivateRecallRequest(IReadOnlyList<Guid>? StockLotIds);

    public sealed record CloseRecallRequest(string? ClosureNote);
}
