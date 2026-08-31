namespace GreenLand.Application.Features.Emr.Encounters.DTOs;

public sealed record EncounterDto(
    Guid Id,
    Guid PatientId,
    string EncounterType,
    string Status,
    string Reason,
    string? ChiefComplaint,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    string Facility,
    string? Department,
    Guid? FacilityItemId,
    Guid? DepartmentItemId,
    string? DepartmentName,
    Guid? ProviderId,
    string? ProviderName,
    string? Location,
    string? Disposition,
    string? DispositionNotes,
    DateTimeOffset CreatedAt);
