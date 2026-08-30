using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// An Employee Loan / Salary Advance / Emergency Advance (spec §63) -- the one Compensation &amp; Benefits
/// sub-module the spec explicitly requires real payroll integration for ("automatically integrate
/// installments with payroll"). <see cref="TotalRepayable"/>/<see cref="MonthlyInstallment"/> are computed
/// once at <see cref="Create"/> from simple (non-compounding) flat interest -- a real, honest formula, not
/// a generic amortization/interest engine, matching this build's "fixed fields, never a DSL" convention.
/// A real approval step (<see cref="Approve"/>) gates <see cref="Disburse"/>, which is what makes the loan
/// eligible for <see cref="ApplyInstallment"/> -- the method <c>PayrollCalculationRunner</c> calls once per
/// pay period, for every <see cref="LoanStatus.Active"/> loan with <see cref="Balance"/> &gt; 0, to post a
/// synthetic "Loan Repayment" deduction line and shrink the balance in the same calculation pass.
/// <see cref="ApplyInstallment"/> deliberately caps the deducted amount at the remaining balance, so the
/// final installment never overdraws the loan by the rounding remainder the flat division can leave behind.
/// </summary>
public sealed class EmployeeLoan : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public LoanType LoanType { get; private set; }

    public decimal Principal { get; private set; }

    public decimal? InterestRate { get; private set; }

    public int NumberOfInstallments { get; private set; }

    public decimal TotalRepayable { get; private set; }

    public decimal MonthlyInstallment { get; private set; }

    public DateOnly StartDate { get; private set; }

    public decimal Balance { get; private set; }

    public LoanStatus Status { get; private set; }

    public string? Reason { get; private set; }

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public DateTimeOffset? DisbursedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public string? CancellationReason { get; private set; }

    private EmployeeLoan()
    {
    }

    public static EmployeeLoan Create(
        Guid employeeId, LoanType loanType, decimal principal, decimal? interestRate, int numberOfInstallments, DateOnly startDate, string? reason)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (principal <= 0)
            throw new ArgumentException("Principal must be greater than zero.", nameof(principal));

        if (interestRate is < 0)
            throw new ArgumentException("Interest rate cannot be negative.", nameof(interestRate));

        if (numberOfInstallments <= 0)
            throw new ArgumentException("Number of installments must be greater than zero.", nameof(numberOfInstallments));

        var totalRepayable = Math.Round(principal + principal * (interestRate ?? 0m) / 100m, 2, MidpointRounding.AwayFromZero);
        var monthlyInstallment = Math.Round(totalRepayable / numberOfInstallments, 2, MidpointRounding.AwayFromZero);

        return new EmployeeLoan
        {
            EmployeeId = employeeId,
            LoanType = loanType,
            Principal = principal,
            InterestRate = interestRate,
            NumberOfInstallments = numberOfInstallments,
            TotalRepayable = totalRepayable,
            MonthlyInstallment = monthlyInstallment,
            StartDate = startDate,
            Balance = totalRepayable,
            Status = LoanStatus.PendingApproval,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAt)
    {
        if (Status != LoanStatus.PendingApproval)
            throw new InvalidOperationException("Only a pending loan can be approved.");

        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approved-by is required.", nameof(approvedBy));

        Status = LoanStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAt = approvedAt;
    }

    public void Disburse(DateTimeOffset disbursedAt)
    {
        if (Status != LoanStatus.Approved)
            throw new InvalidOperationException("Only an approved loan can be disbursed.");

        Status = LoanStatus.Active;
        DisbursedAt = disbursedAt;
    }

    /// <summary>Applies one payroll period's repayment, capped at the remaining balance. Returns the
    /// actual amount deducted -- normally <see cref="MonthlyInstallment"/>, but less on the final
    /// installment when the flat division leaves a rounding remainder. Flips to
    /// <see cref="LoanStatus.Completed"/> once the balance reaches zero.</summary>
    public decimal ApplyInstallment(decimal amount)
    {
        if (Status != LoanStatus.Active)
            throw new InvalidOperationException("Only an active loan can have an installment applied.");

        if (amount <= 0)
            throw new ArgumentException("Installment amount must be greater than zero.", nameof(amount));

        var actualAmount = Math.Min(amount, Balance);
        Balance -= actualAmount;

        if (Balance == 0)
            Status = LoanStatus.Completed;

        return actualAmount;
    }

    /// <summary>Credits a previously-applied installment back onto the balance -- the counterpart
    /// <see cref="ApplyInstallment"/> never needed until a payroll run carrying that installment gets
    /// reversed (spec §48 financial-controls gap-analysis finding: reversal previously only negated payslip
    /// lines, silently leaving the loan's real balance short-repaid). Re-opens a loan that
    /// <see cref="ApplyInstallment"/> had just completed -- the reversed installment is exactly what
    /// finished it, so undoing it must undo the completion too.</summary>
    public void ReverseInstallment(decimal amount)
    {
        if (Status is not (LoanStatus.Active or LoanStatus.Completed))
            throw new InvalidOperationException("Only an active or completed loan can have an installment reversed.");

        if (amount <= 0)
            throw new ArgumentException("Reversed amount must be greater than zero.", nameof(amount));

        Balance += amount;
        Status = LoanStatus.Active;
    }

    public void Reject(string reason)
    {
        if (Status != LoanStatus.PendingApproval)
            throw new InvalidOperationException("Only a pending loan can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Status = LoanStatus.Rejected;
        RejectionReason = reason.Trim();
    }

    public void Cancel(string reason)
    {
        if (Status is not (LoanStatus.PendingApproval or LoanStatus.Approved))
            throw new InvalidOperationException("Only a pending or approved (not yet disbursed) loan can be cancelled.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));

        Status = LoanStatus.Cancelled;
        CancellationReason = reason.Trim();
    }
}
