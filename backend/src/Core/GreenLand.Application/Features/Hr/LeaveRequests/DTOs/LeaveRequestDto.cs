namespace GreenLand.Application.Features.Hr.LeaveRequests.DTOs;

public sealed record LeaveRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid LeaveTypeId,
    string LeaveTypeName,
    string? LeaveTypeArabicName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    bool IsHalfDay,
    string? Reason,
    Guid? AttachmentDocumentId,
    string Status,
    string? CurrentStage,
    string? RejectionReason,
    DateTimeOffset? CancelledAt,
    string? CancelledReason,
    DateTimeOffset CreatedAt,
    bool IsRoutedThroughWorkflowPlatform = false);

public sealed record LeaveRequestApprovalDto(
    Guid Id,
    Guid LeaveRequestId,
    string Stage,
    Guid ApproverId,
    string ApproverName,
    string Decision,
    string? Comments,
    DateTimeOffset DecidedAt);
