using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Pickup;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The outpatient counter (spec §13, §31; HIS-084): the pickup queue, the waiting-area board, the
/// hand-over, the patient's instruction leaflet and the counselling record.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/pickup")]
public sealed class PharmacyPickupController(ISender sender) : ControllerBase
{
    /// <summary>The counter's own queue: who is waiting, for what, and what is ready.</summary>
    [HttpGet("queue")]
    public async Task<IActionResult> Queue(
        [FromQuery] Guid pharmacyLocationId, [FromQuery] bool includeCollected, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPickupQueueQuery(pharmacyLocationId, includeCollected), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The waiting-area screen: ticket numbers and readiness only, never a patient detail.</summary>
    [HttpGet("board")]
    public async Task<IActionResult> Board([FromQuery] Guid pharmacyLocationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPickupBoardQuery(pharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gives an order its ticket number, or returns the one it already has.</summary>
    [HttpPost("tickets")]
    public async Task<IActionResult> IssueTicket(IssuePickupTicketCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("tickets/{id:guid}/call")]
    public async Task<IActionResult> CallTicket(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CallPickupTicketCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Records who took the medicine away, and how they were identified.</summary>
    [HttpPost("handovers")]
    public async Task<IActionResult> Handover(RecordHandoverCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("handovers/{dispenseId:guid}")]
    public async Task<IActionResult> Handover(Guid dispenseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetHandoverQuery(dispenseId), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The patient's leaflet, rendered from structured data in the language asked for.</summary>
    [HttpGet("instructions/{dispenseId:guid}")]
    public async Task<IActionResult> Instructions(
        Guid dispenseId, [FromQuery] CounselingLanguage? language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicationInstructionsQuery(dispenseId, language), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Whether this dispense needs counselling, why, and what has been recorded.</summary>
    [HttpGet("counseling/{dispenseId:guid}")]
    public async Task<IActionResult> Counseling(Guid dispenseId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCounselingForDispenseQuery(dispenseId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("counseling")]
    public async Task<IActionResult> RecordCounseling(RecordCounselingCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("counseling/policy")]
    public async Task<IActionResult> CounselingPolicy([FromQuery] Guid? facilityId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCounselingPolicyQuery(facilityId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("counseling/policy")]
    public async Task<IActionResult> SaveCounselingPolicy(
        SaveCounselingPolicyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    // ---- Governed patient leaflets (spec §31; HIS-119) -------------------------------------------

    /// <summary>The leaflet library: what exists, in which languages, and which versions are published.</summary>
    [HttpGet("leaflets")]
    public async Task<IActionResult> Leaflets(
        [FromQuery] Guid? medicationConceptId,
        [FromQuery] CounselingLanguage? language,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new PatientLeafletsQuery(medicationConceptId, language, includeInactive), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>
    /// Which leaflet to hand over for one medication in one language — or plainly why there is none.
    /// Never 404s for "no leaflet": that is an answer, not a missing resource.
    /// </summary>
    [HttpGet("leaflets/selection")]
    public async Task<IActionResult> SelectLeaflet(
        [FromQuery] Guid medicationConceptId,
        [FromQuery] CounselingLanguage language,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SelectPatientLeafletQuery(medicationConceptId, language), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Every leaflet this dispense's counselling should hand over, with the gaps named.</summary>
    [HttpGet("counseling/{dispenseId:guid}/leaflets")]
    public async Task<IActionResult> DispenseLeaflets(
        Guid dispenseId, [FromQuery] CounselingLanguage language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DispenseLeafletsQuery(dispenseId, language), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("leaflets")]
    public async Task<IActionResult> SaveLeaflet(SavePatientLeafletCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("leaflets/versions")]
    public async Task<IActionResult> SaveLeafletVersion(
        SavePatientLeafletVersionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("leaflets/versions/{id:guid}/publish")]
    public async Task<IActionResult> PublishLeafletVersion(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishPatientLeafletVersionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("leaflets/versions/{id:guid}/retire")]
    public async Task<IActionResult> RetireLeafletVersion(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RetirePatientLeafletVersionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
