namespace GreenLand.Application.Features.Hr.AttendanceAdjustments.DTOs;

public sealed record AttendanceAdjustmentRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    DateOnly AttendanceDate,
    string AdjustmentType,
    DateTimeOffset? RequestedCheckInAt,
    DateTimeOffset? RequestedCheckOutAt,
    string Reason,
    string Status,
    string? CurrentStage,
    DateTimeOffset CreatedAt);

public sealed record AttendanceAdjustmentApprovalDto(
    Guid Id,
    Guid AttendanceAdjustmentRequestId,
    string Stage,
    Guid ApproverId,
    string ApproverName,
    string Decision,
    string? Comments,
    DateTimeOffset DecidedAt);
