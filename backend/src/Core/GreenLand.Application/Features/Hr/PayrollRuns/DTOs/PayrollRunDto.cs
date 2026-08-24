namespace GreenLand.Application.Features.Hr.PayrollRuns.DTOs;

public sealed record PayrollRunDto(
    Guid Id,
    string PayrollRunNumber,
    Guid? FacilityId,
    string? FacilityName,
    string RunType,
    DateOnly PayPeriodStart,
    DateOnly PayPeriodEnd,
    string Status,
    string? CurrentApprovalStage,
    bool HasExceptions,
    string? ExceptionSummary,
    Guid? AdjustsPayrollRunId,
    Guid? ReversalOfPayrollRunId,
    string? RejectionReason,
    string? CancellationReason,
    string? ReversalReason,
    DateTimeOffset? FinalizedAt,
    DateTimeOffset? LockedAt,
    DateTimeOffset CreatedAt);

public sealed record PayrollRunApprovalDto(
    Guid Id,
    Guid PayrollRunId,
    string Stage,
    Guid ApproverId,
    string ApproverName,
    string Decision,
    string? Comments,
    DateTimeOffset DecidedAt);
