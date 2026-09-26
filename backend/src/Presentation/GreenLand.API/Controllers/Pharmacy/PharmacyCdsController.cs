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
[Route("api/v{version:apiVersion}/pharmacy/cds")]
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

    // ---- Alert fatigue (spec §17; HIS-123) --------------------------------------------------------

    /// <summary>
    /// Every rule kind with its fire count, override rate and the commonest override reason.
    /// A kind with nothing behind it reports "no data" rather than a measured zero, and cannot be
    /// proposed for demotion.
    /// </summary>
    [HttpGet("alert-fatigue")]
    public async Task<IActionResult> AlertFatigue(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? facilityId,
        [FromQuery] decimal? overrideRateThreshold,
        [FromQuery] int? minimumFires,
        CancellationToken cancellationToken)
    {
        // FacilityId is set rather than passed: FacilityScopeBehavior corrects it in place for a
        // restricted caller, so a request can never read another site by asking for it.
        var result = await sender.Send(
            new AlertFatigueReportQuery(fromDate, toDate, overrideRateThreshold, minimumFires) { FacilityId = facilityId },
            cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The demotion proposals and where each one got to.</summary>
    [HttpGet("demotions")]
    public async Task<IActionResult> Demotions([FromQuery] bool openOnly, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CdsDemotionProposalsQuery(openOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Proposes that a rule be made quieter. The evidence is re-measured server-side rather than
    /// taken from the form: a proposal whose numbers can be typed is not evidence.
    /// </summary>
    [HttpPost("demotions")]
    public async Task<IActionResult> ProposeDemotion(
        ProposeCdsDemotionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Accepts or declines a proposal. Accepting cuts a new CdsRule version through the ordinary
    /// governed path, so the change is versioned like any other.
    /// </summary>
    [HttpPost("demotions/{id:guid}/decide")]
    public async Task<IActionResult> DecideDemotion(
        Guid id, DecideDemotionRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DecideCdsDemotionCommand(id, request.Accept, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record DecideDemotionRequest(bool Accept, string Notes);
}
