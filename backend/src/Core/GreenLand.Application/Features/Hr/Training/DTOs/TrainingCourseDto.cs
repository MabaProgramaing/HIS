namespace GreenLand.Application.Features.Hr.Training.DTOs;

public sealed record TrainingCourseDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    string? Description,
    decimal? DurationHours,
    bool IsMandatory,
    int? ValidityMonths,
    Guid? PositionId,
    Guid? JobId,
    Guid? OrgUnitId,
    Guid? FacilityId,
    bool IsActive,
    DateTimeOffset CreatedAt);
