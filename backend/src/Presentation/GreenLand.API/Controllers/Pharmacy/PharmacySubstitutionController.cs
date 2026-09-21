using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Substitution;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Substitution rules and prescriber acknowledgement (spec §40; HIS-097): when a pharmacist may
/// dispense an alternative, and the record of the prescriber agreeing where the rule says they must.
/// </summary>
[ApiController]
[Authorize]
[Route("api/pharmacy/substitution")]
public sealed class PharmacySubstitutionController(ISender sender) : ControllerBase
{
    /// <summary>The hospital's rules, most specific first.</summary>
    [HttpGet("rules")]
    public async Task<IActionResult> Rules(
        [FromQuery] Guid? facilityId, [FromQuery] bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListSubstitutionRulesQuery(facilityId, activeOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("rules")]
    public async Task<IActionResult> SaveRule(SaveSubstitutionRuleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("rules/{id:guid}")]
    public async Task<IActionResult> WithdrawRule(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateSubstitutionRuleCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The swaps waiting on a prescriber's answer.</summary>
    [HttpGet("acknowledgements")]
    public async Task<IActionResult> Acknowledgements(
        [FromQuery] Guid? pharmacyOrderId, [FromQuery] bool pendingOnly = true, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new ListSubstitutionAcknowledgementsQuery(pharmacyOrderId, pendingOnly), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Asks the prescriber whether pharmacy may give something else.</summary>
    [HttpPost("acknowledgements")]
    public async Task<IActionResult> Request(
        RequestSubstitutionAcknowledgementCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The prescriber's answer. Declining requires a reason.</summary>
    [HttpPost("acknowledgements/{id:guid}/decision")]
    public async Task<IActionResult> Decide(Guid id, DecisionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new DecideSubstitutionAcknowledgementCommand(id, request.Acknowledged, request.Note), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record DecisionRequest(bool Acknowledged, string? Note);
}
