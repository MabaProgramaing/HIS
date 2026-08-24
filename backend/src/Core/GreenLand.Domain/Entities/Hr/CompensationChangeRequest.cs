using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A manager-proposed salary increase (spec §60), routed through the same fixed sequential-approval-chain
/// shape as <see cref="PayrollRun"/>/<see cref="LeaveRequest"/> (HR review, then Finance review).
/// <see cref="CurrentSalary"/> is snapshotted at proposal time -- the same principle
/// <see cref="LeaveRequest.TotalDays"/> already applies -- so a later contract change never retroactively
/// rewrites what was actually being reviewed. Grade Range and Compa-Ratio are deliberately not stored
/// columns: they are computed at read time from the employee's matched <see cref="SalaryBand"/>, the same
/// "computed in the DTO, not persisted" scoping already applied to Compa-Ratio itself. Performance Score
/// and Department Budget are honest optional fields -- no Performance or Budget module exists yet in this
/// codebase to source real values from, so HR/Finance either enter a number by hand or leave them blank;
/// fabricating a computed source for either would misrepresent data this build doesn't actually have.
/// Final approval creates a new <see cref="EmploymentContract"/> revision carrying <see cref="ProposedSalary"/>
/// as the new <see cref="EmploymentContract.BaseSalary"/> and immediately activates it (superseding the
/// employee's current contract in the same transaction) -- see <c>ApproveCompensationChangeRequestCommandHandler</c>.
/// </summary>
public sealed class CompensationChangeRequest : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public CompensationChangeType ChangeType { get; private set; }

    public decimal CurrentSalary { get; private set; }

    public decimal ProposedSalary { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public string? Justification { get; private set; }

    public decimal? PerformanceScore { get; private set; }

    public decimal? DepartmentBudgetAmount { get; private set; }

    public CompensationRequestStatus Status { get; private set; }

    public CompensationApprovalStage? CurrentStage { get; private set; }

    public string? RejectionReason { get; private set; }

    public string? CancelledReason { get; private set; }

    public Guid? ResultingContractId { get; private set; }

    private CompensationChangeRequest()
    {
    }

    public static CompensationChangeRequest Create(
        Guid employeeId,
        CompensationChangeType changeType,
        decimal currentSalary,
        decimal proposedSalary,
        DateOnly effectiveDate,
        string? justification,
        decimal? performanceScore,
        decimal? departmentBudgetAmount)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (currentSalary < 0)
            throw new ArgumentException("Current salary cannot be negative.", nameof(currentSalary));

        if (proposedSalary <= currentSalary)
            throw new ArgumentException("Proposed salary must be greater than the current salary.", nameof(proposedSalary));

        if (performanceScore is < 0 or > 100)
            throw new ArgumentException("Performance score must be between 0 and 100.", nameof(performanceScore));

        return new CompensationChangeRequest
        {
            EmployeeId = employeeId,
            ChangeType = changeType,
            CurrentSalary = currentSalary,
            ProposedSalary = proposedSalary,
            EffectiveDate = effectiveDate,
            Justification = string.IsNullOrWhiteSpace(justification) ? null : justification.Trim(),
            PerformanceScore = performanceScore,
            DepartmentBudgetAmount = departmentBudgetAmount,
            Status = CompensationRequestStatus.Draft
        };
    }

    public void SubmitForApproval()
    {
        if (Status != CompensationRequestStatus.Draft)
            throw new InvalidOperationException("Only a draft request can be submitted for approval.");

        Status = CompensationRequestStatus.Pending;
        CurrentStage = CompensationApprovalStage.HrReview;
    }

    /// <summary>Advances to the next stage, or to <see cref="CompensationRequestStatus.Approved"/> once
    /// Finance clears it -- the same shape as <see cref="PayrollRun.AdvanceApproval"/>.</summary>
    public void AdvanceApproval()
    {
        if (Status != CompensationRequestStatus.Pending || CurrentStage is null)
            throw new InvalidOperationException("This request is not awaiting approval.");

        if (CurrentStage == CompensationApprovalStage.HrReview)
        {
            CurrentStage = CompensationApprovalStage.FinanceReview;
        }
        else
        {
            Status = CompensationRequestStatus.Approved;
            CurrentStage = null;
        }
    }

    /// <summary>Records the <see cref="EmploymentContract"/> revision the final approval produced --
    /// called by the handler in the same transaction as the last <see cref="AdvanceApproval"/> call.</summary>
    public void LinkResultingContract(Guid contractId)
    {
        if (Status != CompensationRequestStatus.Approved)
            throw new InvalidOperationException("Only an approved request can be linked to a resulting contract.");

        ResultingContractId = contractId;
    }

    public void Reject(string reason)
    {
        if (Status != CompensationRequestStatus.Pending)
            throw new InvalidOperationException("Only a request still awaiting approval can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Status = CompensationRequestStatus.Rejected;
        CurrentStage = null;
        RejectionReason = reason.Trim();
    }

    public void Cancel(string? reason)
    {
        if (Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.Pending))
            throw new InvalidOperationException("Only a draft or pending request can be cancelled.");

        Status = CompensationRequestStatus.Cancelled;
        CurrentStage = null;
        CancelledReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
