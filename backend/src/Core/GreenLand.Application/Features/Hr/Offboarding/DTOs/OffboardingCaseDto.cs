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
    string? ExitInterviewManagerFeedback,
    string? ExitInterviewWorkEnvironmentFeedback,
    string? ExitInterviewCompensationFeedback,
    string? ExitInterviewCareerFeedback,
    bool? ExitInterviewRehireRecommended,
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

public sealed record KnowledgeTransferTaskDto(
    Guid Id,
    Guid OffboardingCaseId,
    string Description,
    Guid? SuccessorEmployeeId,
    string? SuccessorEmployeeName,
    DateOnly DueDate,
    string Status,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt);
