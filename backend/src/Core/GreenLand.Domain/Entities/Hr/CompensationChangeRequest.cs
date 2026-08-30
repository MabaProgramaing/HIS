using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A manager-proposed salary increase (spec §60), routed through the shared HIS workflow platform (definition
/// code <c>"hr-compensation-change-approval"</c>, seeded/published by <c>WorkflowDefinitionSeeder</c>) instead
/// of a hardcoded stage enum -- the same <c>Features/Workflow/Integration/HrLeave</c> seam
/// <see cref="LeaveRequest"/> uses, replacing an earlier retrofit onto an HR-local generic workflow engine that
/// duplicated the shared platform (see the HR spec gap-analysis doc). This entity only owns its own terminal
/// outcome (<see cref="MarkApproved"/>/<see cref="MarkRejected"/>/<see cref="MarkReturnedForModification"/>),
/// applied by <c>Features/Workflow/Integration/HrCompensation/ApplyCompensationWorkflowOutcomeHandler</c> once
/// the platform instance reaches a terminal state (Approved vs. Returned is disambiguated from the actual
/// recorded <c>WorkflowDecision</c>, since the engine advances past both non-Rejected outcomes the same way).
/// Submitting a request when the platform can't route it (no linked manager, etc.) degrades to HR's own
/// Approve/Reject screens instead of failing the submission -- see <see cref="LeaveRequest.SubmitForApproval"/>
/// for the identical, deliberate degrade-gracefully principle.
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
        if (Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.ReturnedForModification))
            throw new InvalidOperationException("Only a draft or returned-for-modification request can be submitted for approval.");

        AddDomainEvent(new Events.CompensationChangeRequestSubmittedDomainEvent(Id, EmployeeId));

        Status = CompensationRequestStatus.Pending;
    }

    /// <summary>Revises a draft or returned-for-modification request's terms and resets it back to Draft so
    /// it can be resubmitted -- the real "not a dead end" path <see cref="MarkReturnedForModification"/> needs,
    /// since a request the workflow sent back has nowhere else to go otherwise.</summary>
    public void Revise(decimal proposedSalary, DateOnly effectiveDate, string? justification, decimal? performanceScore, decimal? departmentBudgetAmount)
    {
        if (Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.ReturnedForModification))
            throw new InvalidOperationException("Only a draft or returned-for-modification request can be revised.");

        if (proposedSalary <= CurrentSalary)
            throw new ArgumentException("Proposed salary must be greater than the current salary.", nameof(proposedSalary));

        if (performanceScore is < 0 or > 100)
            throw new ArgumentException("Performance score must be between 0 and 100.", nameof(performanceScore));

        ProposedSalary = proposedSalary;
        EffectiveDate = effectiveDate;
        Justification = string.IsNullOrWhiteSpace(justification) ? null : justification.Trim();
        PerformanceScore = performanceScore;
        DepartmentBudgetAmount = departmentBudgetAmount;
        Status = CompensationRequestStatus.Draft;
        RejectionReason = null;
    }

    public void MarkApproved()
    {
        if (Status != CompensationRequestStatus.Pending)
            throw new InvalidOperationException("Only a request awaiting approval can be approved.");

        Status = CompensationRequestStatus.Approved;
    }

    /// <summary>Records the <see cref="EmploymentContract"/> revision the final approval produced --
    /// called by the handler in the same transaction as <see cref="MarkApproved"/>.</summary>
    public void LinkResultingContract(Guid contractId)
    {
        if (Status != CompensationRequestStatus.Approved)
            throw new InvalidOperationException("Only an approved request can be linked to a resulting contract.");

        ResultingContractId = contractId;
    }

    public void MarkRejected(string? reason)
    {
        if (Status != CompensationRequestStatus.Pending)
            throw new InvalidOperationException("Only a request still awaiting approval can be rejected.");

        Status = CompensationRequestStatus.Rejected;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void MarkReturnedForModification(string? reason)
    {
        if (Status != CompensationRequestStatus.Pending)
            throw new InvalidOperationException("Only a request still awaiting approval can be returned for modification.");

        Status = CompensationRequestStatus.ReturnedForModification;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void Cancel(string? reason)
    {
        if (Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.Pending or CompensationRequestStatus.ReturnedForModification))
            throw new InvalidOperationException("Only a draft, pending, or returned-for-modification request can be cancelled.");

        Status = CompensationRequestStatus.Cancelled;
        CancelledReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
