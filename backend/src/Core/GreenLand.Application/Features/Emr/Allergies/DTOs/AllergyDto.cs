namespace GreenLand.Application.Features.Emr.Allergies.DTOs;

public sealed record AllergyDto(
    Guid Id,
    Guid PatientId,
    string Category,
    string Allergen,
    string ReactionDescription,
    string Severity,
    string Criticality,
    string VerificationStatus,
    string Status,
    DateOnly? OnsetDate,
    string? Notes,
    Guid RecordedBy,
    DateTimeOffset RecordedAt);
