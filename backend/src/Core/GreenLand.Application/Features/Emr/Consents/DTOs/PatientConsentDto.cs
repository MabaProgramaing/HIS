namespace GreenLand.Application.Features.Emr.Consents.DTOs;

public sealed record PatientConsentDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    Guid? ConsentTypeItemId,
    string ConsentTypeName,
    string GivenBy,
    string? GuardianName,
    DateTimeOffset ConsentedAt,
    int Version,
    Guid ProviderId,
    string? WitnessName,
    string? SignatureReference,
    string Status,
    DateTimeOffset? WithdrawnAt,
    string? Notes);
