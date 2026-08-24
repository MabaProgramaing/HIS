namespace GreenLand.Application.Features.Hr.Absences.DTOs;

public sealed record AbsenceRecordDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    DateOnly AbsenceDate,
    string AbsenceType,
    Guid? AttendanceRecordId,
    Guid? LeaveRequestId,
    string? Notes,
    bool IsEscalated,
    DateTimeOffset? EscalatedAt,
    Guid? EscalatedBy,
    string? EscalatedByName,
    string? EscalationNotes);
