namespace GreenLand.Application.Features.Emr.Interoperability.FhirR4;

public sealed record FhirPatient(
    string ResourceType,
    string Id,
    IReadOnlyList<FhirIdentifier> Identifier,
    bool Active,
    IReadOnlyList<FhirHumanName> Name,
    string Gender,
    string BirthDate,
    IReadOnlyList<FhirContactPoint> Telecom,
    IReadOnlyList<FhirAddress> Address);
