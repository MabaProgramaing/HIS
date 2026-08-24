using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One employee's payment line within a <see cref="PayrollBankBatch"/>. <see cref="BankAccountNumberSnapshot"/>
/// is copied from <see cref="Employee.BankAccountNumber"/> at generation time, not a live join -- a later
/// change to an employee's bank details must never retroactively alter an already-generated batch.</summary>
public sealed class PayrollBankPaymentLine : AuditableEntity
{
    public Guid PayrollBankBatchId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public decimal Amount { get; private set; }

    public string? BankAccountNumberSnapshot { get; private set; }

    public PayrollBankPaymentLineStatus Status { get; private set; }

    public string? RejectionReason { get; private set; }

    private PayrollBankPaymentLine()
    {
    }

    public static PayrollBankPaymentLine Create(Guid payrollBankBatchId, Guid employeeId, decimal amount, string? bankAccountNumberSnapshot)
    {
        if (payrollBankBatchId == Guid.Empty)
            throw new ArgumentException("Bank batch is required.", nameof(payrollBankBatchId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (amount <= 0)
            throw new ArgumentException("Payment amount must be greater than zero.", nameof(amount));

        return new PayrollBankPaymentLine
        {
            PayrollBankBatchId = payrollBankBatchId,
            EmployeeId = employeeId,
            Amount = amount,
            BankAccountNumberSnapshot = string.IsNullOrWhiteSpace(bankAccountNumberSnapshot) ? null : bankAccountNumberSnapshot.Trim(),
            Status = PayrollBankPaymentLineStatus.Pending
        };
    }

    public void MarkPaid()
    {
        if (Status != PayrollBankPaymentLineStatus.Pending)
            throw new InvalidOperationException("Only a pending payment line can be marked paid.");

        Status = PayrollBankPaymentLineStatus.Paid;
    }

    public void Reject(string reason)
    {
        if (Status != PayrollBankPaymentLineStatus.Pending)
            throw new InvalidOperationException("Only a pending payment line can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Status = PayrollBankPaymentLineStatus.Rejected;
        RejectionReason = reason.Trim();
    }
}
