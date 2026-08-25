using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.CustomerPayments.Queries.ListCustomerPayments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Records payments received against Posted/PartiallyPaid sales invoices (spec §78-80 Payment
/// Engine / Payment Allocation). A single payment can be allocated across several of the same
/// customer's invoices at once and posts one Journal Entry (Dr Cash for the total, one Cr
/// Receivable line per allocated invoice), marking each invoice Paid or PartiallyPaid in the
/// same call; there is no separate draft/post step.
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

    /// <summary>Records a payment, allocated across one or more of a customer's Posted/PartiallyPaid invoices.</summary>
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
