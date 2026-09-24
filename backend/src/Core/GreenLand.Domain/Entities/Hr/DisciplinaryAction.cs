using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One outcome (Warning/Action, spec §80) recorded against a <see cref="DisciplinaryCase"/>. Requires a
/// real HR sign-off (<see cref="ApproveByHr"/>) before it can be <see cref="Issue"/>d, and once issued can
/// be <see cref="FileAppeal"/>-ed and <see cref="ResolveAppeal"/>-d, closing the loop the spec's own
/// Warning/Action → Appeal → Closure flow describes.
///
/// <para>
/// <b>"Real" is now carried by a line of code and not by this sentence (HIS-179).</b> Until then
/// <see cref="ApproveByHr"/> took the approver as <b>a display string off the wire</b>, validated only as
/// non-empty and at most 200 characters — so any caller holding <c>hr:disciplinary:write</c> could record
/// <b>any person</b> as the HR approver of a disciplinary action, and the audit row would agree with them.
/// The word "real" in the sentence above was the only thing asserting the control, which is the same shape
/// HIS-151 found one layer over: a comment describing a guarantee nothing enforced.
/// </para>
/// </summary>
public sealed class DisciplinaryAction : AuditableEntity
{
    public Guid CaseId { get; private set; }

    public DisciplinaryActionType ActionType { get; private set; }

    public string Description { get; private set; } = null!;

    public DateOnly? SuspensionStartDate { get; private set; }

    public DateOnly? SuspensionEndDate { get; private set; }

    public DisciplinaryActionStatus Status { get; private set; }

    /// <summary>
    /// The HR approver as a name somebody typed — <b>the shape this field had until HIS-179, and nothing
    /// writes it any more</b>. Actions approved since carry <see cref="HrApprovedByUserId"/> instead.
    ///
    /// <para>
    /// It is kept rather than dropped because dropping it is the worse option: rows approved before the
    /// change would become <b>unattributable</b>, and a typed name is weak evidence but it is not no
    /// evidence. Which of the two fields is populated tells a reader which era a row belongs to, and that
    /// distinction is itself worth having — the old rows are exactly the ones whose approver <em>cannot</em>
    /// be trusted.
    /// </para>
    /// </summary>
    public string? HrApprovedBy { get; private set; }

    /// <summary>
    /// The user who approved this action (HIS-179) — <b>assigned from the authenticated caller, never taken
    /// from the request</b>.
    ///
    /// <para>
    /// <b>Assigned rather than validated, deliberately.</b> Twelve HR commands carry an
    /// <c>ApproverId</c> on the wire and have <c>ApproverIdentityBehavior</c> refuse it when it is not the
    /// caller's own. That closes the hole, but a validated client-supplied actor is still a client-supplied
    /// actor: the field exists, so a future caller, a future behaviour registration or a direct
    /// <c>Handle()</c> call can still put someone else's identity in it. Here the field is <b>gone from the
    /// command</b>, so the defect cannot be expressed at all.
    /// </para>
    ///
    /// <para>
    /// A user id and not a username, for the reason <c>JournalEntry.CreatedByUserId</c> already records: a
    /// username is a mutable display string, and anything comparing them stops working the moment somebody
    /// is renamed. Null for actions approved before HIS-179 — see <see cref="HrApprovedBy"/>.
    /// </para>
    /// </summary>
    public Guid? HrApprovedByUserId { get; private set; }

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

    /// <param name="approvedByUserId">The approving user's id, which the caller of this method takes from
    /// the authenticated principal. The signature is a <see cref="Guid"/> rather than a string so that
    /// "whatever name was typed" is not expressible here either — the type is the enforcement.</param>
    public void ApproveByHr(Guid approvedByUserId, DateTimeOffset approvedAt)
    {
        if (Status != DisciplinaryActionStatus.Proposed)
            throw new InvalidOperationException("Only a proposed action can receive HR approval.");

        if (approvedByUserId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approvedByUserId));

        HrApprovedByUserId = approvedByUserId;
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
