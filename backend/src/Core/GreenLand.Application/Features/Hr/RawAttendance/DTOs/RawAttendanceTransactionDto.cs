namespace GreenLand.Application.Features.Hr.RawAttendance.DTOs;

public sealed record RawAttendanceTransactionDto(
    Guid Id,
    Guid? DeviceId,
    string? DeviceName,
    Guid EmployeeId,
    string EmployeeName,
    DateTimeOffset PunchTimestamp,
    string PunchType,
    string Source,
    string? Location,
    Guid? ImportBatchId,
    DateTimeOffset ReceivedAt);
