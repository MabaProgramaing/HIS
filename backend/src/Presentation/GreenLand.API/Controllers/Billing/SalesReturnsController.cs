using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.SalesReturns;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Sales returns against posted invoices (spec §184, §186): line- and quantity-level, reversing revenue, tax and
/// the receivable, and restocking delivered goods at the cost they shipped at.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/sales-returns")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class SalesReturnsController(ISender sender) : ControllerBase
{
    /// <summary>Lists sales returns, newest first, optionally for one invoice.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? salesInvoiceId, CancellationToken cancellationToken) =>
        (await sender.Send(new ListSalesReturnsQuery(salesInvoiceId), cancellationToken)).ToActionResult(this);

    /// <summary>Each line of a posted invoice with how much of it can still be returned.</summary>
    [HttpGet("returnable/{salesInvoiceId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Returnable(Guid salesInvoiceId, CancellationToken cancellationToken) =>
        (await sender.Send(new GetReturnableInvoiceLinesQuery(salesInvoiceId), cancellationToken)).ToActionResult(this);

    /// <summary>Records and posts a return.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateSalesReturnCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
