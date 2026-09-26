using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.ThreeWayMatch;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Three-way match data: what was ordered, what was accepted, and what was invoiced. Inventory does
/// not own accounts payable — it stores no posting, approval, or payment state — but it does own the
/// two sides of the comparison an AP layer cannot compute for itself. The match is against
/// <em>accepted</em> quantity rather than received, because paying for goods that failed inspection
/// is precisely what the match exists to catch.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/invoice-matching")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class InvoiceMatchingController(ISender sender) : ControllerBase
{
    /// <summary>
    /// The matching worklist: purchase orders whose receipts have cleared inspection. An order with
    /// nothing inspected does not appear — there is no accepted quantity to match against yet.
    /// </summary>
    /// <param name="varianceOnly">When true, returns only orders whose invoices are out of tolerance.</param>
    [HttpGet("worklist")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Worklist([FromQuery] bool varianceOnly, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMatchingWorklistQuery(varianceOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The full three-way comparison for one purchase order: ordered against accepted against
    /// invoiced, per item and in total, with the captured invoice references and their match status.
    /// </summary>
    [HttpGet("{purchaseOrderId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetMatch(Guid purchaseOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetThreeWayMatchQuery(purchaseOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Captures a supplier invoice against a purchase order and evaluates the match immediately,
    /// flagging quantity and price variances that fall outside the invoice's tolerances. Fails if the
    /// order does not exist, if the named goods receipt belongs to a different order, or if the same
    /// supplier invoice has already been captured against this order.
    /// </summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CaptureInvoice(CaptureInvoiceReferenceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetMatch), new { purchaseOrderId = command.PurchaseOrderId, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }
}
