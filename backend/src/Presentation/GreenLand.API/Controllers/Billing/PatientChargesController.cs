using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.PatientCharges;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Patient charges captured from clinical modules (spec §41): what a patient was given, awaiting a price and an
/// invoice. Today the source is a dispensed medication line, delivered by the pharmacy charge event.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/patient-charges")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PatientChargesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? patientId, [FromQuery] Guid? encounterId, [FromQuery] PatientChargeStatus? status, CancellationToken cancellationToken) =>
        (await sender.Send(new ListPatientChargesQuery(patientId, encounterId, status), cancellationToken)).ToActionResult(this);

    /// <summary>Raises one credit note for the quantity returned after an invoice, for the charges still waiting on it.</summary>
    [HttpPost("credit-returns")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> CreditReturns(CreditReturnedPatientChargesCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    /// <summary>The price list patient charges are priced from when invoicing names none.</summary>
    [HttpGet("policy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPolicy(CancellationToken cancellationToken) =>
        (await sender.Send(new GetPatientChargePolicyQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Sets (or with null clears) the default price list for patient charges.</summary>
    [HttpPut("policy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetPolicy(SetPatientChargePolicyCommand command, CancellationToken cancellationToken) =>
        (await sender.Send(command, cancellationToken)).ToActionResult(this);

    /// <summary>Drafts one sales invoice for the open charges of an encounter or a patient.</summary>
    [HttpPost("invoice")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Invoice(InvoicePatientChargesCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
