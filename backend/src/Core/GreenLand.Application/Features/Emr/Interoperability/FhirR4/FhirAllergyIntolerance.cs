namespace GreenLand.Application.Features.Emr.Interoperability.FhirR4;

public sealed record FhirAllergyReaction(string? Description, string? Severity);

public sealed record FhirAllergyIntolerance(
    string ResourceType,
    string Id,
    FhirCodeableConcept ClinicalStatus,
    FhirCodeableConcept VerificationStatus,
    IReadOnlyList<string> Category,
    string Criticality,
    FhirCodeableConcept Code,
    FhirReference Patient,
    string? OnsetDateTime,
    IReadOnlyList<FhirAllergyReaction> Reaction);
