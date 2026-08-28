using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// An employee expense claim header (spec §64). <see cref="TotalAmount"/> is a running sum of this claim's
/// <see cref="ExpenseClaimLine"/> rows, recalculated by the handler via <see cref="RecalculateTotal"/>
/// whenever a line is added/updated/removed, and only while still <see cref="ExpenseClaimStatus.Draft"/>.
/// Approval (<see cref="Status"/>/<see cref="CurrentStage"/>) and reimbursement
/// (<see cref="ReimbursementStatus"/>) are deliberately two separate tracked concepts, matching spec §64's
/// own field list ("Approval" and "Reimbursement status" listed separately) -- a claim can be fully
/// Approved yet still awaiting the actual payment. Reimbursement stops at <see cref="MarkReimbursed"/>
/// recording a real paid-at timestamp; it deliberately does not also fabricate a payslip line -- unlike
/// Loans/Advances, the spec never says "integrate with payroll" for expense reimbursement, and this build's
/// bank-payment/off-cycle-payment machinery (spec §57) has no honest way to disburse outside a payroll run
/// today, so this stays a standalone record rather than a fabricated integration. The Manager/Finance chain
/// is routed through the shared workflow platform's "hr-expense-claim-approval" definition (the claimant's
/// own direct manager, then the Finance Approver role -- the same role Requisition's finance stage uses)
/// when it can resolve both stages' assignees, degrading to HR's own Approve/Reject screens otherwise -- see
/// <c>Features/Workflow/Integration/HrExpenseClaim/StartExpenseClaimApprovalWorkflowHandler</c>.
/// </summary>
public sealed class ExpenseClaim : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public string ClaimNumber { get; private set; } = null!;

    public string Currency { get; private set; } = null!;

    public Guid? CostCenterId { get; private set; }

    public decimal TotalAmount { get; private set; }

    public ExpenseClaimStatus Status { get; private set; }

    public ExpenseApprovalStage? CurrentStage { get; private set; }

    public ExpenseReimbursementStatus ReimbursementStatus { get; private set; }

    public DateTimeOffset? ReimbursedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public string? CancellationReason { get; private set; }

    private ExpenseClaim()
    {
    }

    public static ExpenseClaim Create(Guid employeeId, string claimNumber, string currency, Guid? costCenterId)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(claimNumber))
            throw new ArgumentException("Claim number is required.", nameof(claimNumber));

        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.", nameof(currency));

        return new ExpenseClaim
        {
            EmployeeId = employeeId,
            ClaimNumber = claimNumber.Trim().ToUpperInvariant(),
            Currency = currency.Trim().ToUpperInvariant(),
            CostCenterId = costCenterId,
            TotalAmount = 0,
            Status = ExpenseClaimStatus.Draft,
            ReimbursementStatus = ExpenseReimbursementStatus.NotReimbursed
        };
    }

    public void RecalculateTotal(decimal totalAmount)
    {
        if (Status != ExpenseClaimStatus.Draft)
            throw new InvalidOperationException("Only a draft claim's total can be recalculated.");

        if (totalAmount < 0)
            throw new ArgumentException("Total amount cannot be negative.", nameof(totalAmount));

        TotalAmount = totalAmount;
    }

    public void SubmitForApproval()
    {
        if (Status != ExpenseClaimStatus.Draft)
            throw new InvalidOperationException("Only a draft claim can be submitted for approval.");

        if (TotalAmount <= 0)
            throw new InvalidOperationException("A claim with no expense lines cannot be submitted.");

        AddDomainEvent(new Events.ExpenseClaimSubmittedForApprovalDomainEvent(Id, EmployeeId));

        Status = ExpenseClaimStatus.Pending;
        CurrentStage = ExpenseApprovalStage.ManagerReview;
    }

    /// <summary>Advances to the next stage, or to <see cref="ExpenseClaimStatus.Approved"/> once Finance
    /// clears it -- the same shape as <see cref="PayrollRun.AdvanceApproval"/>.</summary>
    public void AdvanceApproval()
    {
        if (Status != ExpenseClaimStatus.Pending || CurrentStage is null)
            throw new InvalidOperationException("This claim is not awaiting approval.");

        if (CurrentStage == ExpenseApprovalStage.ManagerReview)
        {
            CurrentStage = ExpenseApprovalStage.FinanceReview;
        }
        else
        {
            Status = ExpenseClaimStatus.Approved;
            CurrentStage = null;
        }
    }

    public void Reject(string reason)
    {
        if (Status != ExpenseClaimStatus.Pending)
            throw new InvalidOperationException("Only a claim still awaiting approval can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Status = ExpenseClaimStatus.Rejected;
        CurrentStage = null;
        RejectionReason = reason.Trim();
    }

    public void Cancel(string? reason)
    {
        if (Status is not (ExpenseClaimStatus.Draft or ExpenseClaimStatus.Pending))
            throw new InvalidOperationException("Only a draft or pending claim can be cancelled.");

        Status = ExpenseClaimStatus.Cancelled;
        CurrentStage = null;
        CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void MarkReimbursed(DateTimeOffset reimbursedAt)
    {
        if (Status != ExpenseClaimStatus.Approved)
            throw new InvalidOperationException("Only an approved claim can be marked reimbursed.");

        if (ReimbursementStatus == ExpenseReimbursementStatus.Reimbursed)
            throw new InvalidOperationException("This claim has already been reimbursed.");

        ReimbursementStatus = ExpenseReimbursementStatus.Reimbursed;
        ReimbursedAt = reimbursedAt;
    }
}
