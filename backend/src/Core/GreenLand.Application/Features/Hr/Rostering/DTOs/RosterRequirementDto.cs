namespace GreenLand.Application.Features.Hr.Rostering.DTOs;

public sealed record RosterRequirementDto(
    Guid Id,
    Guid OrgUnitId,
    string OrgUnitName,
    Guid ShiftId,
    string ShiftName,
    Guid JobId,
    string JobName,
    string? DayOfWeek,
    int MinimumCount,
    int? MinimumJobGradeLevel,
    bool IsActive);
