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
    DateTimeOffset? CompletedAt);
