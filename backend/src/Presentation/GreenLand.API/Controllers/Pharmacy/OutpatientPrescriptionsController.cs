using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Outpatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Outpatient prescriptions (spec §13; HIS-083): supply, repeats, validity and the refill rules that
/// decide whether the next one may go out today.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/outpatient")]
public sealed class OutpatientPrescriptionsController(ISender sender) : ControllerBase
{
    /// <summary>A patient's prescriptions, or the one on an order, each with its refill history.</summary>
    [HttpGet("prescriptions")]
    public async Task<IActionResult> Prescriptions(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? pharmacyOrderId,
        [FromQuery] bool openOnly,
        [FromQuery] Guid? facilityId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new OutpatientPrescriptionsQuery(patientId, pharmacyOrderId, openOnly, facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Whether this prescription may be filled now, and if not, what stands in the way.</summary>
    [HttpGet("prescriptions/{id:guid}/refill-check")]
    public async Task<IActionResult> RefillCheck(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CheckRefillEligibilityQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Turns a pharmacy order into a prescription: quantity per fill, repeats, validity.</summary>
    [HttpPost("prescriptions")]
    public async Task<IActionResult> Create(CreateOutpatientPrescriptionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Enters a prescription written elsewhere, where the facility's policy allows it.</summary>
    [HttpPost("prescriptions/external")]
    public async Task<IActionResult> EnterExternal(
        EnterExternalPrescriptionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("policy")]
    public async Task<IActionResult> Policy([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOutpatientDispensingPolicyQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("policy")]
    public async Task<IActionResult> SavePolicy(
        SaveOutpatientDispensingPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
