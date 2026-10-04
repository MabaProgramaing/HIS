using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.PatientProfile;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The patient medication profile (HIS-065): one page per patient -- flags, the HIS-055 parameters
/// card, the orders still in the pipeline, and a timeline of everything pharmacy did for them.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/patients")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PatientMedicationProfileController(ISender sender) : ControllerBase
{
    /// <param name="kinds">Timeline kinds to keep (order, verification, clarification, dispense, delivery, reversal, return, intervention); all when omitted.</param>
    [HttpGet("{patientId:guid}/profile")]
    public async Task<IActionResult> Profile(
        Guid patientId,
        [FromQuery] string[]? kinds,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetPatientMedicationProfileQuery(
                patientId,
                kinds is { Length: > 0 } ? kinds : null,
                fromDate,
                toDate,
                pageNumber == 0 ? 1 : pageNumber,
                pageSize == 0 ? 50 : pageSize),
            cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// §18 profile completeness (HIS-127): home medications, current medications, administrations,
    /// allergies and labs, each figure carrying where it came from, who recorded it and how old it is,
    /// plus the named gaps -- the things nobody recorded, said out loud instead of left blank.
    /// </summary>
    /// <param name="encounterId">Which admission to read against; the patient's latest when omitted.</param>
    /// <param name="labDays">How far back laboratory results are shown (default 30 days).</param>
    [HttpGet("{patientId:guid}/profile/completeness")]
    public async Task<IActionResult> Completeness(
        Guid patientId,
        [FromQuery] Guid? encounterId,
        [FromQuery] int labDays,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetMedicationProfileCompletenessQuery(patientId, encounterId, labDays == 0 ? 30 : labDays),
            cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// §18's single "what changed since admission" view (HIS-127): the home list beside what the
    /// patient is on now, with the reconciliation decision recorded for each, and the rows where the
    /// decision and the chart disagree listed first.
    /// </summary>
    [HttpGet("{patientId:guid}/profile/changes-since-admission")]
    public async Task<IActionResult> ChangesSinceAdmission(
        Guid patientId,
        [FromQuery] Guid? encounterId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicationChangesSinceAdmissionQuery(patientId, encounterId), cancellationToken);
        return result.ToActionResult(this);
    }
}
