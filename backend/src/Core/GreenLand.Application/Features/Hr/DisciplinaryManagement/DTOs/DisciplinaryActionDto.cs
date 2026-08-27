namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;

public sealed record DisciplinaryActionDto(
    Guid Id,
    Guid CaseId,
    string ActionType,
    string Description,
    DateOnly? SuspensionStartDate,
    DateOnly? SuspensionEndDate,
    string Status,
    string? HrApprovedBy,
    DateTimeOffset? HrApprovedAt,
    string? HrRejectionReason,
    DateTimeOffset? IssuedAt,
    string? AppealReason,
    DateTimeOffset? AppealFiledAt,
    string? AppealOutcome,
    string? AppealNotes,
    DateTimeOffset? AppealResolvedAt,
    string? AcknowledgedBy,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset CreatedAt);
