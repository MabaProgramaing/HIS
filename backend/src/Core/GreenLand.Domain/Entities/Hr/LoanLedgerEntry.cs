using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One immutable loan-balance movement (spec §63 P1 gap-analysis finding: loans/advances were a
/// single mutable <see cref="EmployeeLoan.Balance"/> field, not an append-only ledger, unlike leave
/// balances) -- append-only, no Update/Delete, mirroring <see cref="LeaveLedgerEntry"/> exactly. Posted
/// alongside every real balance-affecting operation <see cref="EmployeeLoan"/> actually has today:
/// <see cref="LoanLedgerEntryType.Disbursed"/> once, when the loan becomes an active debt
/// (<see cref="EmployeeLoan.Disburse"/>), and <see cref="LoanLedgerEntryType.Repayment"/> each time
/// <see cref="EmployeeLoan.ApplyInstallment"/> actually deducts something (a normal payroll-period
/// installment, or a final-settlement lump-sum payoff). No Adjustment/WriteOff type exists because no
/// command in this codebase produces one yet -- adding a ledger entry type for a feature that doesn't
/// exist would be exactly the "simulate what doesn't yet exist" anti-pattern this codebase deliberately
/// avoids elsewhere (see <c>IntegrationMessageLog</c>'s own doc comment on the same principle).</summary>
public sealed class LoanLedgerEntry : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid LoanId { get; private set; }

    public LoanLedgerEntryType EntryType { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public string? ReferenceType { get; private set; }

    public Guid? ReferenceId { get; private set; }

    public string? Notes { get; private set; }

    private LoanLedgerEntry()
    {
    }

    public static LoanLedgerEntry Create(
        Guid employeeId,
        Guid loanId,
        LoanLedgerEntryType entryType,
        decimal amount,
        DateOnly effectiveDate,
        string? referenceType,
        Guid? referenceId,
        string? notes)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (loanId == Guid.Empty)
            throw new ArgumentException("Loan is required.", nameof(loanId));

        if (amount <= 0)
            throw new ArgumentException("Ledger amounts are posted as a positive magnitude.", nameof(amount));

        return new LoanLedgerEntry
        {
            EmployeeId = employeeId,
            LoanId = loanId,
            EntryType = entryType,
            Amount = amount,
            EffectiveDate = effectiveDate,
            ReferenceType = string.IsNullOrWhiteSpace(referenceType) ? null : referenceType.Trim(),
            ReferenceId = referenceId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }
}
