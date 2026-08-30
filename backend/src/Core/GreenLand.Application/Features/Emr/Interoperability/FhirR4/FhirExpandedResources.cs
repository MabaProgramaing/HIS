namespace GreenLand.Application.Features.Emr.Interoperability.FhirR4;

// The second tranche of read-only FHIR R4 mappings (spec §74): Observation, Immunization,
// Procedure, DiagnosticReport, MedicationAdministration, DocumentReference, and the Bundle
// wrapper for the patient summary. Same hand-rolled minimal-record approach as FhirCommon --
// each record serializes to a valid (if sparse) R4 resource.

public sealed record FhirQuantity(decimal? Value, string? Unit);

public sealed record FhirObservationComponent(FhirCodeableConcept Code, FhirQuantity? ValueQuantity);

public sealed record FhirObservationReferenceRange(string? Text);

public sealed record FhirObservation(
    string ResourceType,
    string Id,
    string Status,
    IReadOnlyList<FhirCodeableConcept> Category,
    FhirCodeableConcept Code,
    FhirReference Subject,
    string? EffectiveDateTime,
    FhirQuantity? ValueQuantity,
    string? ValueString,
    IReadOnlyList<FhirCodeableConcept>? Interpretation,
    IReadOnlyList<FhirObservationReferenceRange>? ReferenceRange,
    IReadOnlyList<FhirObservationComponent>? Component);

public sealed record FhirImmunizationProtocol(int? DoseNumberPositiveInt);

public sealed record FhirImmunization(
    string ResourceType,
    string Id,
    string Status,
    FhirCodeableConcept VaccineCode,
    FhirReference Patient,
    string OccurrenceDateTime,
    string? LotNumber,
    FhirCodeableConcept? Route,
    FhirCodeableConcept? Site,
    IReadOnlyList<FhirImmunizationProtocol>? ProtocolApplied);

public sealed record FhirProcedurePerformer(FhirReference Actor);

public sealed record FhirProcedure(
    string ResourceType,
    string Id,
    string Status,
    FhirCodeableConcept Code,
    FhirReference Subject,
    FhirReference? Encounter,
    string PerformedDateTime,
    IReadOnlyList<FhirProcedurePerformer>? Performer,
    FhirCodeableConcept? Outcome,
    IReadOnlyList<FhirCodeableConcept>? Complication);

public sealed record FhirDiagnosticReport(
    string ResourceType,
    string Id,
    string Status,
    IReadOnlyList<FhirCodeableConcept> Category,
    FhirCodeableConcept Code,
    FhirReference Subject,
    string? EffectiveDateTime,
    string? Issued,
    string? Conclusion);

public sealed record FhirMedicationAdministrationDosage(string? Text, FhirCodeableConcept? Route);

public sealed record FhirMedicationAdministration(
    string ResourceType,
    string Id,
    string Status,
    FhirCodeableConcept MedicationCodeableConcept,
    FhirReference Subject,
    string? EffectiveDateTime,
    FhirCodeableConcept? StatusReason,
    FhirMedicationAdministrationDosage? Dosage);

public sealed record FhirAttachment(string ContentType, string? Title, long? Size);

public sealed record FhirDocumentContent(FhirAttachment Attachment);

public sealed record FhirDocumentReference(
    string ResourceType,
    string Id,
    string Status,
    FhirCodeableConcept Type,
    FhirReference Subject,
    string Date,
    string? Description,
    IReadOnlyList<FhirDocumentContent> Content);

public sealed record FhirBundleEntry(string FullUrl, object Resource);

public sealed record FhirBundle(
    string ResourceType,
    string Id,
    string Type,
    int Total,
    IReadOnlyList<FhirBundleEntry> Entry);
