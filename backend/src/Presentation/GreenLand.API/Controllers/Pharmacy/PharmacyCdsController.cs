using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Cds;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Governed clinical decision support (spec §17, §19; HIS-087): how loudly each kind of finding is
/// shown here, which rules judged a given signature, and pharmacy's request for a prescriber to
/// confirm or correct a recorded allergy.
/// </summary>
[ApiController]
[Authorize]
[Route("api/pharmacy/cds")]
public sealed class PharmacyCdsController(ISender sender) : ControllerBase
{
    /// <summary>The rules in force: facility row, then enterprise, then the built-in defaults.</summary>
    [HttpGet("rules")]
    public async Task<IActionResult> Rules([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CdsRulesQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Changes a rule. Never an edit in place: the successor is the next version.</summary>
    [HttpPut("rules")]
    public async Task<IActionResult> SaveRule(SaveCdsRuleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The rules one verification was judged by, with their versions (spec §17).</summary>
    [HttpGet("verifications/{id:guid}/rule-evaluations")]
    public async Task<IActionResult> RuleEvaluations(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VerificationRuleEvaluationsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Asks the prescriber to confirm or correct a recorded allergy (spec §19).</summary>
    [HttpPost("allergy-clarifications")]
    public async Task<IActionResult> RequestAllergyClarification(
        RequestAllergyClarificationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("allergy-clarifications/{pharmacyOrderId:guid}")]
    public async Task<IActionResult> AllergyClarifications(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AllergyClarificationsQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }
}
