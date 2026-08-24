using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One debit or credit line within a <see cref="PayrollJournalEntry"/>. Exactly one of
/// <see cref="DebitAmount"/>/<see cref="CreditAmount"/> is non-zero, matching real double-entry
/// bookkeeping.</summary>
public sealed class PayrollJournalLine : AuditableEntity
{
    public Guid PayrollJournalEntryId { get; private set; }

    public string AccountCode { get; private set; } = null!;

    public string AccountName { get; private set; } = null!;

    public decimal DebitAmount { get; private set; }

    public decimal CreditAmount { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public Guid? PayrollComponentId { get; private set; }

    private PayrollJournalLine()
    {
    }

    public static PayrollJournalLine Create(
        Guid payrollJournalEntryId, string accountCode, string accountName, decimal debitAmount, decimal creditAmount, Guid? employeeId, Guid? payrollComponentId)
    {
        if (payrollJournalEntryId == Guid.Empty)
            throw new ArgumentException("Payroll journal entry is required.", nameof(payrollJournalEntryId));

        if (string.IsNullOrWhiteSpace(accountCode))
            throw new ArgumentException("Account code is required.", nameof(accountCode));

        if (debitAmount > 0 == creditAmount > 0)
            throw new ArgumentException("Exactly one of debit or credit amount must be greater than zero.", nameof(debitAmount));

        return new PayrollJournalLine
        {
            PayrollJournalEntryId = payrollJournalEntryId,
            AccountCode = accountCode.Trim(),
            AccountName = accountName.Trim(),
            DebitAmount = debitAmount,
            CreditAmount = creditAmount,
            EmployeeId = employeeId,
            PayrollComponentId = payrollComponentId
        };
    }
}
