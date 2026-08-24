namespace GreenLand.Application.Features.Hr.EmployeeShiftAssignments.DTOs;

public sealed record EmployeeShiftAssignmentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid ShiftId,
    string ShiftCode,
    string ShiftName,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);
