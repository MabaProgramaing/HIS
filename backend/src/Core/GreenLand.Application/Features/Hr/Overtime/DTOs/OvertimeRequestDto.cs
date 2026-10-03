namespace GreenLand.Application.Features.Hr.Overtime.DTOs;

public sealed record OvertimeRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid RequestedByEmployeeId,
    string RequestedByEmployeeName,
    string Type,
    DateOnly OvertimeDate,
    decimal RequestedHours,
    string? Reason,
    string Status,
    Guid? ApproverId,
    string? ApproverName,
    string? ApprovalComments,
    DateTimeOffset? ApprovedAt,
    int? ValidatedActualMinutes,
    DateTimeOffset? ValidatedAt,
    DateTimeOffset CreatedAt);
