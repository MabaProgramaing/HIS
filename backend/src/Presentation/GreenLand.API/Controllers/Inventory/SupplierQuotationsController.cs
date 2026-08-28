using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Quotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// Supplier quotations (spec §6.4). A quotation is bound to the RFQ version it answered. Lines are
/// awarded individually so a buyer can split-source across suppliers; awarding is a distinct grant
/// from capturing, and awarding an expired quotation needs a further override permission.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/quotations")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SupplierQuotationsController(ISender sender) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await sender.Send(new GetSupplierQuotationByIdQuery(id), ct);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Capture(CaptureSupplierQuotationCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/award")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Award(Guid id, [FromBody] AwardQuotationLinesCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command with { QuotationId = id }, ct);
        return result.ToActionResult(this);
    }
}
