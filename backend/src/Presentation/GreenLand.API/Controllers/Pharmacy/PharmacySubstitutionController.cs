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
[Route("api/v{version:apiVersion}/pharmacy/substitution")]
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

    // ---- Therapeutic interchange protocols (HIS-118) ---------------------------------------------

    /// <summary>
    /// The approved interchanges for a medication, with the conditions and dose mapping that govern
    /// each. An interchange without a dose mapping is a visible gap, not a one-for-one swap.
    /// </summary>
    [HttpGet("interchange/protocols/{medicationConceptId:guid}")]
    public async Task<IActionResult> InterchangeProtocols(Guid medicationConceptId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new InterchangeProtocolsQuery(medicationConceptId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Writes the protocol onto an approved interchange: the conditions it may be applied under and
    /// the dose each ordered strength becomes. Replaces both wholesale.
    /// </summary>
    [HttpPut("interchange/protocols")]
    public async Task<IActionResult> SaveInterchangeProtocol(
        SaveInterchangeProtocolCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// What the protocol makes of swapping this order for that medication: the hospital's rule, the
    /// conditions met or not, and the mapped dose. Read before applying, so a pharmacist sees the
    /// dose change before making it.
    /// </summary>
    [HttpGet("interchange/orders/{pharmacyOrderId:guid}/evaluate")]
    public async Task<IActionResult> EvaluateInterchange(
        Guid pharmacyOrderId, [FromQuery] Guid alternativeConceptId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new EvaluateInterchangeQuery(pharmacyOrderId, alternativeConceptId), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Applies an approved interchange. A forbidding rule stops it; a rule requiring the prescriber's
    /// agreement raises the request and waits; an unmet protocol condition requires a written reason
    /// and is recorded as outside protocol.
    /// </summary>
    [HttpPost("interchange/orders/{pharmacyOrderId:guid}/apply")]
    public async Task<IActionResult> ApplyInterchange(
        Guid pharmacyOrderId, [FromBody] ApplyInterchangeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ApplyTherapeuticInterchangeCommand(
                pharmacyOrderId, request.AlternativeConceptId, request.ReasonItemId, request.OutsideProtocolReason),
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Ordered versus dispensed, at concept level, for one order.</summary>
    [HttpGet("interchange/orders/{pharmacyOrderId:guid}")]
    public async Task<IActionResult> OrderInterchanges(Guid pharmacyOrderId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new OrderInterchangesQuery(pharmacyOrderId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record DecisionRequest(bool Acknowledged, string? Note);

    public sealed record ApplyInterchangeRequest(
        Guid AlternativeConceptId,
        Guid? ReasonItemId = null,
        string? OutsideProtocolReason = null);
}
