namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.DTOs;

public sealed record DisciplinaryActionDto(
    Guid Id,
    Guid CaseId,
    string ActionType,
    string Description,
    DateOnly? SuspensionStartDate,
    DateOnly? SuspensionEndDate,
    string Status,
    /// <param name="HrApprovedBy">Historical only — the typed name, for actions approved before HIS-179.</param>
    /// <param name="HrApprovedByUserId">The approving user, for actions approved since. Exactly one of the
    /// two is populated on an approved action, and which one says whether the approver can be trusted.</param>
    string? HrApprovedBy,
    Guid? HrApprovedByUserId,
    DateTimeOffset? HrApprovedAt,
    string? HrRejectionReason,
    DateTimeOffset? IssuedAt,
    string? AppealReason,
    DateTimeOffset? AppealFiledAt,
    string? AppealOutcome,
    string? AppealNotes,
    DateTimeOffset? AppealResolvedAt,
    /// <param name="AcknowledgedBy">Historical only — the typed name, for rows signed before HIS-189.</param>
    /// <param name="AcknowledgedByEmployeeId">Who signed: the employee the case is about.</param>
    /// <param name="AcknowledgementRecordedByUserId">Who wrote it down, which is a different fact.</param>
    string? AcknowledgedBy,
    Guid? AcknowledgedByEmployeeId,
    Guid? AcknowledgementRecordedByUserId,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset CreatedAt);
