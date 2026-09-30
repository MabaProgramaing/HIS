namespace GreenLand.Application.Features.Hr.Rostering.DTOs;

public sealed record RosterPeriodDto(
    Guid Id,
    Guid OrgUnitId,
    string OrgUnitName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? LockedAt,
    DateTimeOffset? ClosedAt);

/// <summary>
/// One rostered shift. The times come from the joined <c>Shift</c> the projection already reads:
/// without them the only thing a roster can tell someone about their own next shift is its name,
/// and "Day 12h" is not an answer to "when do I start?".
/// </summary>
public sealed record RosterEntryDto(
    Guid Id,
    Guid RosterPeriodId,
    Guid? EmployeeId,
    string? EmployeeName,
    Guid ShiftId,
    string ShiftCode,
    string ShiftName,
    DateOnly EntryDate,
    string? Notes,
    TimeOnly ShiftStartTime,
    TimeOnly ShiftEndTime,
    bool ShiftCrossesMidnight);

public sealed record RosterEntryChangeLogDto(
    Guid Id,
    Guid RosterEntryId,
    Guid? PreviousEmployeeId,
    string? PreviousEmployeeName,
    Guid? NewEmployeeId,
    string? NewEmployeeName,
    string? ChangeReason,
    DateTimeOffset ChangedAt);

public sealed record RosterConflictDto(
    Guid Id,
    Guid RosterPeriodId,
    Guid? RosterEntryId,
    Guid? EmployeeId,
    string? EmployeeName,
    string Type,
    string Severity,
    string Description,
    DateTimeOffset? ResolvedAt);
