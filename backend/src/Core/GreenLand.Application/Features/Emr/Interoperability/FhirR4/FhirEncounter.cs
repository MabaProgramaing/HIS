namespace GreenLand.Application.Features.Emr.Interoperability.FhirR4;

public sealed record FhirEncounter(
    string ResourceType,
    string Id,
    string Status,
    FhirCoding Class,
    FhirReference Subject,
    FhirPeriod Period,
    IReadOnlyList<FhirCodeableConcept> ReasonCode,
    FhirReference? ServiceProvider);
