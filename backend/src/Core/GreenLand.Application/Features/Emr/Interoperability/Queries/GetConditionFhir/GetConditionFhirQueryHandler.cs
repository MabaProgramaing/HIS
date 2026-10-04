using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Interoperability.Queries.GetConditionFhir;

/// <summary>
/// Maps a Diagnosis to a FHIR R4 Condition resource (spec §74). `code` is built directly from
/// the diagnosis's own ClinicalCode (spec §71's terminology metadata), not a bare string --
/// this is the "Terminology" adapter Phase 18 asks for, surfacing already-captured coding rather
/// than a new subsystem. Every Diagnosis in this system is encounter-scoped (unlike Problem),
/// so `category` is always "encounter-diagnosis".
/// </summary>
public sealed class GetConditionFhirQueryHandler(
    IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<GetConditionFhirQuery, Result<FhirCondition>>
{
    private const string ConditionCategorySystem = "http://terminology.hl7.org/CodeSystem/condition-category";
    private const string ConditionClinicalSystem = "http://terminology.hl7.org/CodeSystem/condition-clinical";

    public async Task<Result<FhirCondition>> Handle(GetConditionFhirQuery request, CancellationToken cancellationToken)
    {
        var diagnosis = await dbContext.Diagnoses
            .AsNoTracking()
            .Where(d => d.Id == request.Id)
            .Select(d => new
            {
                d.Id,
                d.PatientId,
                d.EncounterId,
                d.Status,
                d.DiagnosedAt,
                d.ClinicalText,
                CodeSystem = d.Code.System,
                CodeValue = d.Code.Code,
                CodeDisplay = d.Code.Display,
                CodeVersion = d.Code.SystemVersion,
                ConfidentialityLevel = dbContext.Patients
                    .Where(p => p.Id == d.PatientId)
                    .Select(p => p.ConfidentialityLevel)
                    .FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (diagnosis is null)
            return Result.Failure<FhirCondition>(Error.NotFound("Diagnosis.NotFound", $"Diagnosis '{request.Id}' was not found."));

        var resource = new FhirCondition(
            "Condition",
            diagnosis.Id.ToString(),
            new FhirCodeableConcept([new FhirCoding(ConditionClinicalSystem, ToFhirClinicalStatus(diagnosis.Status), diagnosis.Status.ToString())], null),
            new FhirCodeableConcept([new FhirCoding(CodingSystems.Canonical(diagnosis.CodeSystem), diagnosis.CodeValue, diagnosis.CodeDisplay, diagnosis.CodeVersion)], diagnosis.ClinicalText),
            [new FhirCodeableConcept([new FhirCoding(ConditionCategorySystem, "encounter-diagnosis", "Encounter Diagnosis")], null)],
            new FhirReference($"Patient/{diagnosis.PatientId}"),
            new FhirReference($"Encounter/{diagnosis.EncounterId}"),
            diagnosis.DiagnosedAt.ToString("O"));

        // Gated since HIS-187, through the same call that records the export: a confidential patient is
        // refused here exactly as they are at the internal door, and the refusal is audited against
        // this door by name. The resource above is built and discarded on a refusal -- nothing is
        // disclosed, and the alternative (checking before mapping) would put the decision in a
        // different place in each handler.
        if (await FhirChartAccessAudit.GateAndRecordAsync(
            auditService, currentUser, diagnosis.PatientId, diagnosis.ConfidentialityLevel,
            nameof(Diagnosis), diagnosis.Id, "Condition", cancellationToken) is { } denied)
        {
            return Result.Failure<FhirCondition>(denied);
        }

        return Result.Success(resource);
    }

    private static string ToFhirClinicalStatus(DiagnosisStatus status) => status switch
    {
        DiagnosisStatus.Active => "active",
        DiagnosisStatus.Resolved => "resolved",
        DiagnosisStatus.RuledOut => "inactive",
        _ => "inactive",
    };
}
