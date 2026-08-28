using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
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
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct)
    {
        var result = await sender.Send(new ListRfqsQuery(status), ct);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetRfqByIdQuery(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateRfqCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/send")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Send(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new SendRfqCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/amend")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Amend(Guid id, [FromBody] AmendRfqCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { Id = id }, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new CloseRfqCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new CancelRfqCommand(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/invitations/{supplierId:guid}/response")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordInvitationResponse(
        Guid id, Guid supplierId, [FromBody] InvitationResponseRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new RecordRfqInvitationResponseCommand(id, supplierId, request.Response), ct);
        return result.ToActionResult(this);
    }

    /// <summary>All quotations captured against this RFQ.</summary>
    [HttpGet("{id:guid}/quotations")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListQuotations(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new ListRfqQuotationsQuery(id), ct);
        return result.ToActionResult(this);
    }

    /// <summary>The side-by-side award comparison grid (spec §6.4).</summary>
    [HttpGet("{id:guid}/comparison")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetComparison(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetQuotationComparisonQuery(id), ct);
        return result.ToActionResult(this);
    }
}

public sealed record InvitationResponseRequest(RfqInvitationResponse Response);
