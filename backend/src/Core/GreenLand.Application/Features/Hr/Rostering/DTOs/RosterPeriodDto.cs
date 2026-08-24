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

public sealed record RosterEntryDto(
    Guid Id,
    Guid RosterPeriodId,
    Guid? EmployeeId,
    string? EmployeeName,
    Guid ShiftId,
    string ShiftCode,
    string ShiftName,
    DateOnly EntryDate,
    string? Notes);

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
