namespace GreenLand.Application.Features.Emr.Interoperability.FhirR4;

public sealed record FhirDosage(string? Text, FhirCodeableConcept? Route);

public sealed record FhirMedicationRequest(
    string ResourceType,
    string Id,
    string Status,
    string Intent,
    FhirCodeableConcept MedicationCodeableConcept,
    FhirReference Subject,
    FhirReference? Encounter,
    string? AuthoredOn,
    FhirReference Requester,
    IReadOnlyList<FhirDosage> DosageInstruction);
