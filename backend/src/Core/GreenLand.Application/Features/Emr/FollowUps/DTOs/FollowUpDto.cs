namespace GreenLand.Application.Features.Emr.FollowUps.DTOs;

public sealed record FollowUpDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    Guid? SpecialtyItemId,
    string Specialty,
    DateOnly RecommendedDate,
    Guid? ResponsibleProviderId,
    string? Reason,
    string? Instructions,
    string? AppointmentReference,
    string Status,
    DateTimeOffset? CompletedAt,
    Guid? AppointmentId = null,
    DateTimeOffset? AppointmentStartAt = null,
    string? AppointmentDepartment = null,
    string? AppointmentStatus = null,
    // Outcome measures this follow-up asks for, and those already taken at it (entered-in-error ones excluded).
    IReadOnlyList<string>? RequiredOutcomeInstruments = null,
    IReadOnlyList<string>? RecordedOutcomeInstruments = null);
