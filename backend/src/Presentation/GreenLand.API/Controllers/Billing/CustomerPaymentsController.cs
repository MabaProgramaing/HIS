using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records payments received against Posted sales invoices (spec §78-80 Payment Engine).
/// Full-amount settlement only -- recording a payment posts its Journal Entry (Dr Cash, Cr
/// Receivable) and marks the invoice Paid in one call; there is no separate draft/post step.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/customer-payments")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CustomerPaymentsController(ISender sender) : ControllerBase
{
    /// <summary>Lists customer payments, optionally filtered to one customer.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid? customerId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListCustomerPaymentsQuery(customerId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records a payment against a Posted sales invoice for its full amount.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(RecordCustomerPaymentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
