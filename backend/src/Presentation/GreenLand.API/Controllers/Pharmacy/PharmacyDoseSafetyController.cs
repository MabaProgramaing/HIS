using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.DoseSafety;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Dose safety (spec §20; HIS-088): how old a patient parameter may be here per risk class, and the
/// calculations kept against an order -- renal function with the equation that produced it, the
/// paediatric limits, and the infusion rate.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/dose-safety")]
public sealed class PharmacyDoseSafetyController(ISender sender) : ControllerBase
{
    /// <summary>The freshness policy in force for every risk class: facility row, then enterprise, then the built-in.</summary>
    [HttpGet("parameter-policies")]
    public async Task<IActionResult> ParameterPolicies([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ParameterPoliciesQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sets one risk class's rule for one facility.</summary>
    [HttpPut("parameter-policies")]
    public async Task<IActionResult> SaveParameterPolicy(SaveParameterPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The calculations recorded against an order, newest first.</summary>
    [HttpGet("orders/{pharmacyOrderId:guid}/calculations")]
    public async Task<IActionResult> Calculations(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new OrderDoseCalculationsQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Runs the calculations for an order and keeps the result.</summary>
    [HttpPost("calculations")]
    public async Task<IActionResult> Record(RecordDoseCalculationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
