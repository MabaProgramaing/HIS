namespace GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;

public sealed record AttendancePeriodDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    DateTimeOffset? ReviewStartedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? ExportedAt);
