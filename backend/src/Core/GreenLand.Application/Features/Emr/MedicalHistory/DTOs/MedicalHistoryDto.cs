namespace GreenLand.Application.Features.Emr.MedicalHistory.DTOs;

public sealed record PastMedicalHistoryEntryDto(
    Guid Id, string Condition, string? CodeSystem, string? Code, string? CodeDisplay,
    DateOnly? OnsetDate, string? Notes, string Status, Guid? DiagnosisDefinitionId = null);

public sealed record FamilyHistoryEntryDto(
    Guid Id, string Relationship, string Condition, string? CodeSystem, string? Code, string? CodeDisplay,
    int? AgeOfOnset, string? Notes, Guid? RelationshipItemId = null, Guid? DiagnosisDefinitionId = null);

public sealed record SocialHistoryEntryDto(Guid Id, string Category, string Detail, DateTimeOffset RecordedAt);

public sealed record MedicalHistoryDto(
    IReadOnlyList<PastMedicalHistoryEntryDto> PastMedicalHistory,
    IReadOnlyList<FamilyHistoryEntryDto> FamilyHistory,
    IReadOnlyList<SocialHistoryEntryDto> SocialHistory);
