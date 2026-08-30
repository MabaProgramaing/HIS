namespace GreenLand.Application.Features.Hr.OnCall.DTOs;

public sealed record OnCallAssignmentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid OrgUnitId,
    string OrgUnitName,
    string Type,
    int Priority,
    Guid? BackupEmployeeId,
    string? BackupEmployeeName,
    DateTimeOffset ScheduledStart,
    DateTimeOffset ScheduledEnd);
