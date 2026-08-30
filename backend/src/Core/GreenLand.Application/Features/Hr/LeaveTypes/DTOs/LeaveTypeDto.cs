namespace GreenLand.Application.Features.Hr.LeaveTypes.DTOs;

public sealed record LeaveTypeDto(Guid Id, string Code, string Name, string? ArabicName, bool IsPaid, bool IsActive, bool IsUsedForLateArrivalDeduction);
