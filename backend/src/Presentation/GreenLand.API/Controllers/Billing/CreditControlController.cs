using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Credit;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// The Credit Management Engine (spec §13, §124): customer exposure against limit, the system-wide and per-customer
/// action on a breach (Warn / Block / Require Approval), and the approvals and overrides that let a document past it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/credit")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class CreditControlController(ISender sender) : ControllerBase
{
    [HttpGet("policy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPolicy(CancellationToken cancellationToken) =>
        (await sender.Send(new GetCreditControlPolicyQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Sets what a breach does for every customer without an action of their own.</summary>
    [HttpPut("policy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetPolicy([FromBody] SetCreditControlPolicyCommand command, CancellationToken cancellationToken) =>
        (await sender.Send(command, cancellationToken)).ToActionResult(this);

    /// <summary>Every customer's limit, outstanding, overdue, open orders, exposure and available credit.</summary>
    [HttpGet("exposures")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Exposures([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        (await sender.Send(new ListCreditExposuresQuery(includeInactive), cancellationToken)).ToActionResult(this);

    [HttpGet("customers/{customerId:guid}/exposure")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Exposure(Guid customerId, CancellationToken cancellationToken) =>
        (await sender.Send(new GetCustomerCreditExposureQuery(customerId), cancellationToken)).ToActionResult(this);

    /// <summary>Sets a customer's credit limit (zero = none) and, optionally, their own breach action.</summary>
    [HttpPut("customers/{customerId:guid}/terms")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetTerms(Guid customerId, [FromBody] SetTermsRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetCustomerCreditTermsCommand(customerId, request.CreditLimit, request.CreditLimitAction), cancellationToken))
        .ToActionResult(this);

    /// <summary>What confirming/posting a document of this amount would do to the customer's credit, without doing it.</summary>
    [HttpGet("check")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Check(
        [FromQuery] Guid customerId, [FromQuery] CreditDocumentType documentType, [FromQuery] Guid? documentId, [FromQuery] decimal amount,
        CancellationToken cancellationToken) =>
        (await sender.Send(new CheckCreditQuery(customerId, documentType, documentId, amount), cancellationToken)).ToActionResult(this);

    [HttpGet("approvals")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Approvals(
        [FromQuery] Guid? customerId, [FromQuery] CreditLimitApprovalStatus? status, [FromQuery] Guid? documentId, CancellationToken cancellationToken) =>
        (await sender.Send(new ListCreditLimitApprovalsQuery(customerId, status, documentId), cancellationToken)).ToActionResult(this);

    /// <summary>Routes a document that is over its customer's limit to the credit approval workflow.</summary>
    [HttpPost("approvals")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RequestApproval([FromBody] RequestCreditApprovalCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    public sealed record SetTermsRequest(decimal CreditLimit, CreditLimitAction? CreditLimitAction);
}
