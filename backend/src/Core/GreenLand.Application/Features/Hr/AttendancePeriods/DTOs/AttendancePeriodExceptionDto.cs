namespace GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;

public sealed record AttendancePeriodExceptionDto(
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    DateOnly AttendanceDate,
    bool HasMissingPunch,
    bool IsAbsent);
