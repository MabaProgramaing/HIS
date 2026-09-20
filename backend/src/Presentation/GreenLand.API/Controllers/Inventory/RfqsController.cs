using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Procurement;
using GreenLand.Application.Features.Inventory.Quotations;
using GreenLand.Application.Features.Inventory.Rfqs;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Requests for quotation (spec §6.3). Post-send changes create a new RFQ version rather than
/// silently editing what suppliers were sent, so a captured quotation stays bound to the exact
/// version it answered.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/rfqs")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class RfqsController(ISender sender) : ControllerBase
{
    /// <summary>Lists requests for quotation.</summary>
    /// <param name="status">Restricts results to one lifecycle status.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct)
    {
        var result = await sender.Send(new ListRfqsQuery(status), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Gets one RFQ with its lines and the suppliers invited to quote.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetRfqByIdQuery(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Drafts an RFQ. Suppliers see nothing until it is sent.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateRfqCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>
    /// Issues the RFQ to its invited suppliers. This is the point the document becomes external, so
    /// the lines are fixed from here — later changes go through amend, which suppliers are told about.
    /// </summary>
    [HttpPost("{id:guid}/send")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Send(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new SendRfqCommand(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Amends a sent RFQ. Tracked separately from the original issue because suppliers may have
    /// quoted against the earlier terms and need to know what changed.
    /// </summary>
    [HttpPost("{id:guid}/amend")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Amend(Guid id, [FromBody] AmendRfqCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    /// <summary>Closes the RFQ to further quotes, leaving the ones received to be compared.</summary>
    [HttpPost("{id:guid}/close")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new CloseRfqCommand(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Withdraws the RFQ. Distinct from closing: nothing will be awarded from it.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new CancelRfqCommand(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records whether an invited supplier intends to quote. A declined invitation is worth holding:
    /// it explains a thin comparison later, and it feeds supplier responsiveness.
    /// </summary>
    [HttpPost("{id:guid}/invitations/{supplierId:guid}/response")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordInvitationResponse(
        Guid id, Guid supplierId, [FromBody] InvitationResponseRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new RecordRfqInvitationResponseCommand(id, supplierId, request.Response), ct);
        return result.ToActionResult(this);
    }

    /// <summary>All quotations captured against this RFQ.</summary>
    /// <summary>Lists the quotations received against this RFQ.</summary>
    [HttpGet("{id:guid}/quotations")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListQuotations(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new ListRfqQuotationsQuery(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>The side-by-side award comparison grid (spec §6.4).</summary>
    /// <summary>
    /// Lines up the quotations side by side for award. The comparison is computed on demand rather
    /// than stored, so it always reflects the quotations as they stand now.
    /// </summary>
    [HttpGet("{id:guid}/comparison")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetComparison(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetQuotationComparisonQuery(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// The procurement wizard's comparison (HIS-068): the grid above plus the catalogue's last price
    /// and minimum order per cell, the scorecard per supplier, the best price per row and a
    /// recommended supplier on price alone.
    /// </summary>
    [HttpGet("{id:guid}/quote-comparison")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQuoteComparison(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetQuoteComparisonQuery(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>Suppliers with scorecard and catalogue hints for a set of items -- the wizard's supplier step (HIS-068).</summary>
    [HttpGet("supplier-hints")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSupplierHints([FromQuery] Guid[] itemIds, CancellationToken ct)
    {
        var result = await sender.Send(new GetProcurementSupplierHintsQuery(itemIds ?? []), ct);
        return result.ToActionResult(this);
    }
}

public sealed record InvitationResponseRequest(RfqInvitationResponse Response);
