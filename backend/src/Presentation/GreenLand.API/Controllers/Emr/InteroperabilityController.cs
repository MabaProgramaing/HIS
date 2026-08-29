using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Interoperability;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetAllergyIntoleranceFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetConditionFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetEncounterFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetMedicationRequestFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetPatientFhir;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>
/// Read-only FHIR R4 export mapping (spec §74/§75) -- routes are versioned under /fhir/r4/ so a
/// later R5 adapter can live alongside this one without breaking it. Only 5 resources are mapped
/// (Patient/Encounter/Condition/AllergyIntolerance/MedicationRequest); see
/// PHASE_18_INTEROPERABILITY_BLUEPRINT.md for why the rest are a documented gap rather than
/// built speculatively. Each endpoint is gated by the same permission as reading the underlying
/// internal resource -- exporting it is the same trust level as viewing it internally.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/fhir/r4")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class InteroperabilityController(ISender sender) : ControllerBase
{
    [HttpGet("Patient/{id:guid}")]
    public async Task<IActionResult> GetPatient(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPatientFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("Encounter/{id:guid}")]
    public async Task<IActionResult> GetEncounter(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEncounterFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("Condition/{id:guid}")]
    public async Task<IActionResult> GetCondition(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetConditionFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("AllergyIntolerance/{id:guid}")]
    public async Task<IActionResult> GetAllergyIntolerance(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetAllergyIntoleranceFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("MedicationRequest/{id:guid}")]
    public async Task<IActionResult> GetMedicationRequest(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicationRequestFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>One id space, two sources: a vital-signs set exports as a vital-signs panel, a laboratory result as a lab Observation.</summary>
    [HttpGet("Observation/{id:guid}")]
    public async Task<IActionResult> GetObservation(Guid id, CancellationToken cancellationToken)
    {
        var vitals = await sender.Send(new GetVitalsObservationFhirQuery(id), cancellationToken);

        if (vitals.IsSuccess || vitals.FirstError.Code != "VitalSigns.NotFound")
            return vitals.ToActionResult(this);

        var lab = await sender.Send(new GetLabObservationFhirQuery(id), cancellationToken);
        return lab.ToActionResult(this);
    }

    [HttpGet("Immunization/{id:guid}")]
    public async Task<IActionResult> GetImmunization(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetImmunizationFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("Procedure/{id:guid}")]
    public async Task<IActionResult> GetProcedure(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetProcedureFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Pathology reports and imaging studies share the DiagnosticReport resource type.</summary>
    [HttpGet("DiagnosticReport/{id:guid}")]
    public async Task<IActionResult> GetDiagnosticReport(Guid id, CancellationToken cancellationToken)
    {
        var pathology = await sender.Send(new GetPathologyDiagnosticReportFhirQuery(id), cancellationToken);

        if (pathology.IsSuccess || pathology.FirstError.Code != "PathologyReport.NotFound")
            return pathology.ToActionResult(this);

        var imaging = await sender.Send(new GetImagingDiagnosticReportFhirQuery(id), cancellationToken);
        return imaging.ToActionResult(this);
    }

    [HttpGet("MedicationAdministration/{id:guid}")]
    public async Task<IActionResult> GetMedicationAdministration(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMedicationAdministrationFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("DocumentReference/{id:guid}")]
    public async Task<IActionResult> GetDocumentReference(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDocumentReferenceFhirQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("Patient/{id:guid}/summary")]
    public async Task<IActionResult> GetPatientSummaryBundle(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPatientSummaryBundleQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
