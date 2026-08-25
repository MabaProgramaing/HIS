namespace GreenLand.Application.Features.Hr.Offboarding.DTOs;

public sealed record OffboardingCaseDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    string TerminationReason,
    DateOnly NoticeDate,
    DateOnly LastWorkingDate,
    string InitiatedBy,
    string Status,
    bool ExitInterviewCompleted,
    string? ExitInterviewNotes,
    bool KnowledgeTransferCompleted,
    string? KnowledgeTransferNotes,
    bool ExperienceCertificateIssued,
    Guid? FinalSettlementPayrollRunId,
    bool? RehireEligible,
    string? RehireNotes,
    string? ClosureNotes,
    DateTimeOffset? ClosedAt,
    DateTimeOffset CreatedAt);

public sealed record OffboardingClearanceDto(
    Guid Id,
    Guid OffboardingCaseId,
    string Area,
    string Status,
    string? Notes,
    string? CompletedBy,
    DateTimeOffset? CompletedAt);
