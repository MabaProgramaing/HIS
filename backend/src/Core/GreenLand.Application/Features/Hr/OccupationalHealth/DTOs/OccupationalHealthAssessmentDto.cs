namespace GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;

public sealed record OccupationalHealthAssessmentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string AssessmentType,
    DateOnly ScheduledDate,
    string? Notes,
    string Status,
    string? ConductedBy,
    string? FitnessStatus,
    string? RestrictionDetails,
    DateOnly? RestrictionStartDate,
    DateOnly? RestrictionEndDate,
    DateOnly? NextAssessmentDueDate,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    DateTimeOffset CreatedAt);
