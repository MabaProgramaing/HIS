using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One outcome (Warning/Action, spec §80) recorded against a <see cref="DisciplinaryCase"/>. Requires a
/// real HR sign-off (<see cref="ApproveByHr"/>) before it can be <see cref="Issue"/>d, and once issued can
/// be <see cref="FileAppeal"/>-ed and <see cref="ResolveAppeal"/>-d, closing the loop the spec's own
/// Warning/Action → Appeal → Closure flow describes.
/// </summary>
public sealed class DisciplinaryAction : AuditableEntity
{
    public Guid CaseId { get; private set; }

    public DisciplinaryActionType ActionType { get; private set; }

    public string Description { get; private set; } = null!;

    public DateOnly? SuspensionStartDate { get; private set; }

    public DateOnly? SuspensionEndDate { get; private set; }

    public DisciplinaryActionStatus Status { get; private set; }

    public string? HrApprovedBy { get; private set; }

    public DateTimeOffset? HrApprovedAt { get; private set; }

    public string? HrRejectionReason { get; private set; }

    public DateTimeOffset? IssuedAt { get; private set; }

    public string? AppealReason { get; private set; }

    public DateTimeOffset? AppealFiledAt { get; private set; }

    public DisciplinaryAppealOutcome? AppealOutcome { get; private set; }

    public string? AppealNotes { get; private set; }

    public DateTimeOffset? AppealResolvedAt { get; private set; }

    /// <summary>Employee acknowledgement of this action -- signed-by/signed-at metadata, the same honest
    /// substitute for a real e-signature <see cref="JobDescriptionAcknowledgement"/> already established
    /// (spec §205). Null until <see cref="AcknowledgeByEmployee"/> is called.</summary>
    public string? AcknowledgedBy { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    private DisciplinaryAction()
    {
    }

    public static DisciplinaryAction Create(
        Guid caseId, DisciplinaryActionType actionType, string description,
        DateOnly? suspensionStartDate, DateOnly? suspensionEndDate)
    {
        if (caseId == Guid.Empty)
            throw new ArgumentException("Case is required.", nameof(caseId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        if (actionType == DisciplinaryActionType.Suspension)
        {
            if (suspensionStartDate is null || suspensionEndDate is null)
                throw new ArgumentException("A suspension action requires both a start and end date.", nameof(suspensionEndDate));

            if (suspensionEndDate < suspensionStartDate)
                throw new ArgumentException("Suspension end date cannot be before the start date.", nameof(suspensionEndDate));
        }
        else if (suspensionStartDate is not null || suspensionEndDate is not null)
        {
            throw new ArgumentException("Suspension dates only apply to a Suspension action.", nameof(suspensionStartDate));
        }

        return new DisciplinaryAction
        {
            CaseId = caseId,
            ActionType = actionType,
            Description = description.Trim(),
            SuspensionStartDate = suspensionStartDate,
            SuspensionEndDate = suspensionEndDate,
            Status = DisciplinaryActionStatus.Proposed
        };
    }

    public void ApproveByHr(string approvedBy, DateTimeOffset approvedAt)
    {
        if (Status != DisciplinaryActionStatus.Proposed)
            throw new InvalidOperationException("Only a proposed action can receive HR approval.");

        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approved-by is required.", nameof(approvedBy));

        HrApprovedBy = approvedBy.Trim();
        HrApprovedAt = approvedAt;
        Status = DisciplinaryActionStatus.HrApproved;
    }

    public void RejectByHr(string reason)
    {
        if (Status != DisciplinaryActionStatus.Proposed)
            throw new InvalidOperationException("Only a proposed action can be rejected by HR.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        HrRejectionReason = reason.Trim();
        Status = DisciplinaryActionStatus.Rejected;
    }

    public void Issue(DateTimeOffset issuedAt)
    {
        if (Status != DisciplinaryActionStatus.HrApproved)
            throw new InvalidOperationException("Only an HR-approved action can be issued.");

        IssuedAt = issuedAt;
        Status = DisciplinaryActionStatus.Issued;
    }

    public void FileAppeal(string reason, DateTimeOffset filedAt)
    {
        if (Status != DisciplinaryActionStatus.Issued)
            throw new InvalidOperationException("Only an issued action can be appealed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Appeal reason is required.", nameof(reason));

        AppealReason = reason.Trim();
        AppealFiledAt = filedAt;
        Status = DisciplinaryActionStatus.Appealed;
    }

    public void ResolveAppeal(DisciplinaryAppealOutcome outcome, string? notes, DateTimeOffset resolvedAt)
    {
        if (Status != DisciplinaryActionStatus.Appealed)
            throw new InvalidOperationException("Only an appealed action can have its appeal resolved.");

        AppealOutcome = outcome;
        AppealNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        AppealResolvedAt = resolvedAt;
        Status = DisciplinaryActionStatus.AppealResolved;
    }

    /// <summary>An action still awaiting HR approval, issuance, or appeal resolution — used by <see cref="DisciplinaryCase.Close"/>'s precheck.</summary>
    public bool IsOpen => Status is DisciplinaryActionStatus.Proposed or DisciplinaryActionStatus.HrApproved or DisciplinaryActionStatus.Appealed;

    public void AcknowledgeByEmployee(string acknowledgedBy, DateTimeOffset acknowledgedAt)
    {
        if (IssuedAt is null)
            throw new InvalidOperationException("Only an issued action can be acknowledged by the employee.");

        if (AcknowledgedAt is not null)
            throw new InvalidOperationException("This action has already been acknowledged by the employee.");

        if (string.IsNullOrWhiteSpace(acknowledgedBy))
            throw new ArgumentException("Acknowledged-by is required.", nameof(acknowledgedBy));

        AcknowledgedBy = acknowledgedBy.Trim();
        AcknowledgedAt = acknowledgedAt;
    }
}
