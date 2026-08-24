namespace GreenLand.Application.Features.Emr.Interoperability.FhirR4;

public sealed record FhirCondition(
    string ResourceType,
    string Id,
    FhirCodeableConcept ClinicalStatus,
    FhirCodeableConcept Code,
    IReadOnlyList<FhirCodeableConcept> Category,
    FhirReference Subject,
    FhirReference? Encounter,
    string RecordedDate);
