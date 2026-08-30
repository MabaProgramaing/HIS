using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The Payroll processing lifecycle header (spec §54-55) -- one run per pay period/facility/type.
/// Every transition is guard-then-fail on <see cref="Status"/>, matching <see cref="EmploymentContract"/>'s
/// state machine; the 2-stage HR-then-Finance approval (<see cref="AdvanceApproval"/>) mirrors
/// <see cref="LeaveRequest"/>'s exact shape and remains the fallback path when the shared workflow
/// platform can't route a decision. Routing normally happens through the platform's "hr-payroll-run-approval"
/// definition (Payroll Officer role, then Payroll Finalizer role) -- see
/// <c>Features/Workflow/Integration/HrPayroll/ApplyPayrollWorkflowOutcomeHandler</c>, which replays both
/// stage decisions through <c>ApprovePayrollRunCommandHandler</c> once the platform instance completes.
/// <see cref="CreatedByUserId"/> gives the fallback path (and <c>PostPayrollRunCommandHandler</c>, which sits
/// entirely outside the workflow platform's scope) a real maker/checker check even when no Payroll
/// Officer/Finalizer role has been assigned yet -- the same person who created the run can never also be the
/// one who approves, rejects, or posts it.
/// <see cref="Cancel"/> only works pre-<see cref="PayrollRunStatus.Finalized"/>
/// -- nothing consequential has happened yet. Once <see cref="Lock"/>ed, a run (and every child
/// <see cref="Payslip"/>) has no numeric-edit path at all: the only ways to correct it are a brand-new run
/// referencing this one via <see cref="AdjustsPayrollRunId"/>, or <see cref="Reverse"/> -- spec §128's
/// "business actions instead of deletion" rule for payroll results, applied at the run level.</summary>
public sealed class PayrollRun : AuditableEntity
{
    public string PayrollRunNumber { get; private set; } = null!;

    public Guid? FacilityId { get; private set; }

    /// <summary>The AppUser who created this run, if known -- see the class doc comment's maker/checker note.
    /// Null for system-derived runs (<see cref="CreateReversal"/>) that never went through a fresh human
    /// creation decision.</summary>
    public Guid? CreatedByUserId { get; private set; }

    public PayrollRunType RunType { get; private set; }

    public DateOnly PayPeriodStart { get; private set; }

    public DateOnly PayPeriodEnd { get; private set; }

    public PayrollRunStatus Status { get; private set; }

    public PayrollApprovalStage? CurrentApprovalStage { get; private set; }

    public bool HasExceptions { get; private set; }

    public string? ExceptionSummary { get; private set; }

    public Guid? AdjustsPayrollRunId { get; private set; }

    public Guid? ReversalOfPayrollRunId { get; private set; }

    public string? RejectionReason { get; private set; }

    public string? CancellationReason { get; private set; }

    public string? ReversalReason { get; private set; }

    public DateTimeOffset? FinalizedAt { get; private set; }

    public DateTimeOffset? LockedAt { get; private set; }

    private PayrollRun()
    {
    }

    public static PayrollRun Create(
        string payrollRunNumber, Guid? facilityId, PayrollRunType runType, DateOnly payPeriodStart, DateOnly payPeriodEnd, Guid? adjustsPayrollRunId,
        Guid? createdByUserId = null)
    {
        if (string.IsNullOrWhiteSpace(payrollRunNumber))
            throw new ArgumentException("Payroll run number is required.", nameof(payrollRunNumber));

        if (payPeriodEnd < payPeriodStart)
            throw new ArgumentException("Pay period end cannot be before pay period start.", nameof(payPeriodEnd));

        return new PayrollRun
        {
            PayrollRunNumber = payrollRunNumber.Trim().ToUpperInvariant(),
            FacilityId = facilityId,
            RunType = runType,
            PayPeriodStart = payPeriodStart,
            PayPeriodEnd = payPeriodEnd,
            AdjustsPayrollRunId = adjustsPayrollRunId,
            CreatedByUserId = createdByUserId,
            Status = PayrollRunStatus.Draft
        };
    }

    /// <summary>Builds the mirrored/offsetting run <see cref="Reverse"/> creates -- already
    /// <see cref="PayrollRunStatus.Locked"/>, bypassing the normal Draft-through-approval pipeline
    /// entirely. This is deliberate: the original run's approval already happened; a reversal is a
    /// mechanical, system-derived correction of an already-approved decision, not a fresh payroll decision
    /// that itself needs fabricated approval records.</summary>
    public static PayrollRun CreateReversal(
        string payrollRunNumber, Guid? facilityId, PayrollRunType runType, DateOnly payPeriodStart, DateOnly payPeriodEnd,
        Guid reversalOfPayrollRunId, DateTimeOffset lockedAt)
    {
        var run = Create(payrollRunNumber, facilityId, runType, payPeriodStart, payPeriodEnd, adjustsPayrollRunId: null);
        run.ReversalOfPayrollRunId = reversalOfPayrollRunId;
        run.Status = PayrollRunStatus.Locked;
        run.FinalizedAt = lockedAt;
        run.LockedAt = lockedAt;

        return run;
    }

    public void StartDataCollection()
    {
        if (Status != PayrollRunStatus.Draft)
            throw new InvalidOperationException("Only a draft run can start data collection.");

        Status = PayrollRunStatus.DataCollection;
    }

    /// <summary>The handler is responsible for actually building every <see cref="Payslip"/>/<see cref="PayslipLine"/>
    /// (via the Application-layer calculation runner) before calling this -- this method only records the
    /// resulting exception summary and advances the status. Callable again while still
    /// <see cref="PayrollRunStatus.Calculated"/> to recompute after a correction.</summary>
    public void Calculate(bool hasExceptions, string? exceptionSummary)
    {
        if (Status is not (PayrollRunStatus.DataCollection or PayrollRunStatus.Calculated))
            throw new InvalidOperationException("Only a run in data collection, or already calculated, can be (re)calculated.");

        Status = PayrollRunStatus.Calculated;
        HasExceptions = hasExceptions;
        ExceptionSummary = string.IsNullOrWhiteSpace(exceptionSummary) ? null : exceptionSummary.Trim();
    }

    public void Validate()
    {
        if (Status != PayrollRunStatus.Calculated)
            throw new InvalidOperationException("Only a calculated run can be validated.");

        Status = PayrollRunStatus.Validated;
    }

    public void CompleteExceptionReview()
    {
        if (Status != PayrollRunStatus.Validated)
            throw new InvalidOperationException("Only a validated run can complete exception review.");

        Status = PayrollRunStatus.ExceptionReview;
    }

    public void SubmitForApproval()
    {
        if (Status != PayrollRunStatus.ExceptionReview)
            throw new InvalidOperationException("Only a run that has completed exception review can be submitted for approval.");

        AddDomainEvent(new PayrollRunSubmittedForApprovalDomainEvent(Id, FacilityId));

        Status = PayrollRunStatus.PendingApproval;
        CurrentApprovalStage = PayrollApprovalStage.HrApproval;
    }

    /// <summary>Advances to the next stage, or to <see cref="PayrollRunStatus.Finalized"/> once Finance
    /// clears it -- the same shape as <see cref="LeaveRequest.AdvanceApproval"/>.</summary>
    public void AdvanceApproval(DateTimeOffset finalizedAt)
    {
        if (Status != PayrollRunStatus.PendingApproval || CurrentApprovalStage is null)
            throw new InvalidOperationException("This run is not awaiting approval.");

        if (CurrentApprovalStage == PayrollApprovalStage.HrApproval)
        {
            CurrentApprovalStage = PayrollApprovalStage.FinanceApproval;
        }
        else
        {
            Status = PayrollRunStatus.Finalized;
            CurrentApprovalStage = null;
            FinalizedAt = finalizedAt;

            AddDomainEvent(new PayrollFinalizedDomainEvent(Id, FacilityId, PayPeriodStart, PayPeriodEnd, finalizedAt));
        }
    }

    public void RejectApproval(string reason)
    {
        if (Status != PayrollRunStatus.PendingApproval)
            throw new InvalidOperationException("Only a run awaiting approval can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Status = PayrollRunStatus.Rejected;
        CurrentApprovalStage = null;
        RejectionReason = reason.Trim();
    }

    public void Lock(DateTimeOffset lockedAt)
    {
        if (Status != PayrollRunStatus.Finalized)
            throw new InvalidOperationException("Only a finalized run can be locked.");

        Status = PayrollRunStatus.Locked;
        LockedAt = lockedAt;
    }

    public void GenerateBankPayment()
    {
        if (Status != PayrollRunStatus.Locked)
            throw new InvalidOperationException("Only a locked run can generate a bank payment batch.");

        Status = PayrollRunStatus.BankPaymentGenerated;
    }

    public void Post()
    {
        if (Status != PayrollRunStatus.BankPaymentGenerated)
            throw new InvalidOperationException("Only a run with a generated bank payment batch can be posted.");

        Status = PayrollRunStatus.Posted;
    }

    public void Cancel(string reason)
    {
        if (Status is PayrollRunStatus.Finalized or PayrollRunStatus.Locked or PayrollRunStatus.BankPaymentGenerated
            or PayrollRunStatus.Posted or PayrollRunStatus.Cancelled or PayrollRunStatus.Reversed or PayrollRunStatus.Rejected)
        {
            throw new InvalidOperationException("A finalized, locked, paid, rejected, or already-closed run cannot be cancelled.");
        }

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));

        Status = PayrollRunStatus.Cancelled;
        CurrentApprovalStage = null;
        CancellationReason = reason.Trim();
    }

    /// <summary>Only marks this run reversed -- the handler is responsible for creating the actual
    /// mirrored/offsetting <see cref="PayrollRun"/> and linking it back here via that new run's
    /// <see cref="LinkReversalOf"/>.</summary>
    public void Reverse(string reason)
    {
        if (Status is not (PayrollRunStatus.Locked or PayrollRunStatus.BankPaymentGenerated or PayrollRunStatus.Posted))
            throw new InvalidOperationException("Only a locked, paid, or posted run can be reversed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reversal reason is required.", nameof(reason));

        Status = PayrollRunStatus.Reversed;
        ReversalReason = reason.Trim();
    }

    public void LinkReversalOf(Guid reversedRunId) => ReversalOfPayrollRunId = reversedRunId;
}
