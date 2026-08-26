using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One termination event (spec §97-98) -- the real workflow "Employee.Status = Inactive" is explicitly not
/// allowed to be. Follows this codebase's established case-management shape (compare
/// <see cref="DisciplinaryCase"/>/<see cref="Grievance"/>): a small <see cref="OffboardingCaseStatus"/>
/// state machine drives the lifecycle, with one or more append-only <see cref="OffboardingClearance"/> child
/// rows for the areas that need a real gate.
///
/// Spec §98 lists 18 "possible steps." Modeling each as its own state would produce a rigid,
/// one-state-per-bullet machine that doesn't reflect which steps are actually load-bearing gates versus
/// recorded data, so this entity only gates on the steps that genuinely block progress:
///  - Notice received -&gt; captured by <see cref="Create"/> itself (<see cref="NoticeDate"/>), starting at
///    <see cref="OffboardingCaseStatus.Initiated"/>.
///  - Manager acknowledgement -&gt; <see cref="AcknowledgeByManager"/>.
///  - HR review -&gt; <see cref="CompleteHrReview"/>.
///  - Asset return / IT clearance / Access revocation / Finance clearance / Department clearance /
///    Pharmacy/Laboratory/Library clearance (if relevant) / Loan settlement / Leave settlement -&gt; the
///    <see cref="OffboardingClearance"/> children created when <see cref="StartClearance"/> runs;
///    <see cref="CompleteClearanceStage"/> refuses while any is still open, the same "caller pre-checks and
///    passes the answer in" shape <see cref="DisciplinaryCase.Close"/> already established for its own
///    children.
///  - Final payroll / End-of-service calculation / Final approval -&gt; collapsed into one gate,
///    <see cref="ApproveFinalSettlement"/> -- they are one real action in this build (the handler computes
///    the settlement, creates the real <see cref="PayrollRun"/> of <see cref="PayrollRunType.FinalSettlement"/>,
///    and HR approves the calculated amounts in the same step); the run then continues through its own
///    ordinary Draft-through-Posted lifecycle via the existing PayrollRuns commands, not reinvented here.
///  - Exit interview / Knowledge transfer / Experience certificate -&gt; free-text/flag data recorded via
///    <see cref="RecordExitInterview"/>/<see cref="RecordKnowledgeTransfer"/>/<see cref="MarkExperienceCertificateIssued"/>,
///    callable at any point before <see cref="Close"/> -- none of the three blocks progress in this build
///    (an exit interview no-show or a certificate not yet printed should never hold up separation), and
///    Experience Certificate reuses the existing HR Letter Generation engine (spec §94, Phase 2) to actually
///    produce the document rather than this phase inventing a second one.
///  - "Only then close employment" -&gt; <see cref="Close"/>, the only point <c>Employee.EmploymentStatus</c>
///    actually transitions to <see cref="EmploymentStatus.Terminated"/> (in the command handler, which also
///    composes the existing <c>TerminateContractCommand</c> mechanics and closes the open
///    <see cref="EmploymentAssignment"/> period) -- refuses while any clearance is still open, the same
///    close-refuses-while-children-are-open shape as <see cref="DisciplinaryCase.Close"/>.
/// </summary>
public sealed class OffboardingCase : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public TerminationReason TerminationReason { get; private set; }

    public DateOnly NoticeDate { get; private set; }

    public DateOnly LastWorkingDate { get; private set; }

    public string InitiatedBy { get; private set; } = null!;

    public OffboardingCaseStatus Status { get; private set; }

    public bool ExitInterviewCompleted { get; private set; }

    /// <summary>General/other-notes catch-all for the exit interview -- anything that doesn't fit the
    /// structured feedback fields below. "Reason for leaving" (spec §200) is deliberately not duplicated
    /// here: <see cref="TerminationReason"/>, captured once at <see cref="Create"/>, already answers it.</summary>
    public string? ExitInterviewNotes { get; private set; }

    public string? ExitInterviewManagerFeedback { get; private set; }

    public string? ExitInterviewWorkEnvironmentFeedback { get; private set; }

    public string? ExitInterviewCompensationFeedback { get; private set; }

    public string? ExitInterviewCareerFeedback { get; private set; }

    /// <summary>The exit interviewer's own rehire recommendation -- distinct from <see cref="RehireEligible"/>,
    /// HR's final decision recorded only at <see cref="Close"/>; the two may disagree.</summary>
    public bool? ExitInterviewRehireRecommended { get; private set; }

    public bool KnowledgeTransferCompleted { get; private set; }

    /// <summary>General/other-notes catch-all for knowledge transfer -- the real task list (successor,
    /// due date, outstanding-responsibility tracking, spec §203) lives in the <see cref="KnowledgeTransferTask"/>
    /// child rows instead.</summary>
    public string? KnowledgeTransferNotes { get; private set; }

    public bool ExperienceCertificateIssued { get; private set; }

    public Guid? FinalSettlementPayrollRunId { get; private set; }

    /// <summary>Set only at <see cref="Close"/>, by HR (spec §186's "Rehire eligibility"). Null until then --
    /// there is no honest answer before the case is actually closed.</summary>
    public bool? RehireEligible { get; private set; }

    public string? RehireNotes { get; private set; }

    public string? ClosureNotes { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    private OffboardingCase()
    {
    }

    public static OffboardingCase Create(
        Guid employeeId, TerminationReason terminationReason, DateOnly noticeDate, DateOnly lastWorkingDate, string initiatedBy)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(initiatedBy))
            throw new ArgumentException("Initiated-by is required.", nameof(initiatedBy));

        if (lastWorkingDate < noticeDate)
            throw new ArgumentException("Last working date cannot be before the notice date.", nameof(lastWorkingDate));

        return new OffboardingCase
        {
            EmployeeId = employeeId,
            TerminationReason = terminationReason,
            NoticeDate = noticeDate,
            LastWorkingDate = lastWorkingDate,
            InitiatedBy = initiatedBy.Trim(),
            Status = OffboardingCaseStatus.Initiated
        };
    }

    public void AcknowledgeByManager()
    {
        if (Status != OffboardingCaseStatus.Initiated)
            throw new InvalidOperationException("Only an initiated case can receive manager acknowledgement.");

        Status = OffboardingCaseStatus.ManagerAcknowledged;
    }

    public void CompleteHrReview()
    {
        if (Status != OffboardingCaseStatus.ManagerAcknowledged)
            throw new InvalidOperationException("Only a case acknowledged by the manager can complete HR review.");

        Status = OffboardingCaseStatus.HrReviewed;
    }

    /// <summary>The handler is responsible for actually creating the <see cref="OffboardingClearance"/> child
    /// rows for this case right after this call -- this method only advances the case's own status.</summary>
    public void StartClearance()
    {
        if (Status != OffboardingCaseStatus.HrReviewed)
            throw new InvalidOperationException("Only an HR-reviewed case can start clearance.");

        Status = OffboardingCaseStatus.ClearanceInProgress;
    }

    public void CompleteClearanceStage(bool hasOpenClearances)
    {
        if (Status != OffboardingCaseStatus.ClearanceInProgress)
            throw new InvalidOperationException("Only a case with clearance in progress can complete the clearance stage.");

        if (hasOpenClearances)
            throw new InvalidOperationException("Cannot complete the clearance stage while a clearance area is still pending.");

        Status = OffboardingCaseStatus.ClearanceComplete;
    }

    /// <summary>Records the real <see cref="PayrollRun"/> the handler created for the Final Settlement
    /// (spec §99) and advances the case. The run itself continues through its own ordinary lifecycle.</summary>
    public void ApproveFinalSettlement(Guid finalSettlementPayrollRunId)
    {
        if (Status != OffboardingCaseStatus.ClearanceComplete)
            throw new InvalidOperationException("Only a case with clearance complete can have its final settlement approved.");

        if (finalSettlementPayrollRunId == Guid.Empty)
            throw new ArgumentException("A final settlement payroll run is required.", nameof(finalSettlementPayrollRunId));

        FinalSettlementPayrollRunId = finalSettlementPayrollRunId;
        Status = OffboardingCaseStatus.FinalSettlementApproved;
    }

    public void RecordExitInterview(
        string? managerFeedback, string? workEnvironmentFeedback, string? compensationFeedback, string? careerFeedback,
        bool? rehireRecommended, string? notes)
    {
        if (Status == OffboardingCaseStatus.Closed)
            throw new InvalidOperationException("Cannot record an exit interview on a closed case.");

        ExitInterviewCompleted = true;
        ExitInterviewManagerFeedback = string.IsNullOrWhiteSpace(managerFeedback) ? null : managerFeedback.Trim();
        ExitInterviewWorkEnvironmentFeedback = string.IsNullOrWhiteSpace(workEnvironmentFeedback) ? null : workEnvironmentFeedback.Trim();
        ExitInterviewCompensationFeedback = string.IsNullOrWhiteSpace(compensationFeedback) ? null : compensationFeedback.Trim();
        ExitInterviewCareerFeedback = string.IsNullOrWhiteSpace(careerFeedback) ? null : careerFeedback.Trim();
        ExitInterviewRehireRecommended = rehireRecommended;
        ExitInterviewNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void RecordKnowledgeTransfer(string? notes)
    {
        if (Status == OffboardingCaseStatus.Closed)
            throw new InvalidOperationException("Cannot record knowledge transfer on a closed case.");

        KnowledgeTransferCompleted = true;
        KnowledgeTransferNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void MarkExperienceCertificateIssued()
    {
        if (Status == OffboardingCaseStatus.Closed)
            throw new InvalidOperationException("Cannot record the experience certificate on a closed case.");

        ExperienceCertificateIssued = true;
    }

    public void Close(bool rehireEligible, string? rehireNotes, string? closureNotes, bool hasOpenClearances, DateTimeOffset closedAt)
    {
        if (Status != OffboardingCaseStatus.FinalSettlementApproved)
            throw new InvalidOperationException("Only a case with an approved final settlement can be closed.");

        if (hasOpenClearances)
            throw new InvalidOperationException("Cannot close a case while a clearance area is still pending.");

        Status = OffboardingCaseStatus.Closed;
        RehireEligible = rehireEligible;
        RehireNotes = string.IsNullOrWhiteSpace(rehireNotes) ? null : rehireNotes.Trim();
        ClosureNotes = string.IsNullOrWhiteSpace(closureNotes) ? null : closureNotes.Trim();
        ClosedAt = closedAt;
    }
}
