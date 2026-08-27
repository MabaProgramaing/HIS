using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §57's Bank Payment output for one locked <see cref="PayrollRun"/> -- a real, exportable
/// batch of who-gets-paid-what, not a real bank-file-format transmission (no real bank to test a SWIFT/ACH/
/// per-bank XML format against, so this build stops at a correct, queryable/exportable batch).
/// <see cref="FacilityBankAccountId"/>/<see cref="BankName"/> are spec §129's "Bank Accounts" fix:
/// <see cref="FacilityBankAccountId"/> is the live reference to the disbursing account actually resolved at
/// generation time, and <see cref="BankName"/> is a frozen snapshot of that account's bank name -- a later
/// rename/deactivation of the account must never retroactively alter an already-generated batch, the same
/// principle already applied to <see cref="PayrollBankPaymentLine.BankAccountNumberSnapshot"/>.</summary>
public sealed class PayrollBankBatch : AuditableEntity
{
    public Guid PayrollRunId { get; private set; }

    public string BatchNumber { get; private set; } = null!;

    public Guid FacilityBankAccountId { get; private set; }

    public string? BankName { get; private set; }

    public PayrollBankBatchStatus Status { get; private set; }

    public DateTimeOffset GeneratedAt { get; private set; }

    private PayrollBankBatch()
    {
    }

    public static PayrollBankBatch Create(
        Guid payrollRunId, string batchNumber, Guid facilityBankAccountId, string? bankName, DateTimeOffset generatedAt)
    {
        if (payrollRunId == Guid.Empty)
            throw new ArgumentException("Payroll run is required.", nameof(payrollRunId));

        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("Batch number is required.", nameof(batchNumber));

        if (facilityBankAccountId == Guid.Empty)
            throw new ArgumentException("Facility bank account is required.", nameof(facilityBankAccountId));

        return new PayrollBankBatch
        {
            PayrollRunId = payrollRunId,
            BatchNumber = batchNumber.Trim().ToUpperInvariant(),
            FacilityBankAccountId = facilityBankAccountId,
            BankName = string.IsNullOrWhiteSpace(bankName) ? null : bankName.Trim(),
            Status = PayrollBankBatchStatus.Generated,
            GeneratedAt = generatedAt
        };
    }

    public void MarkSubmitted()
    {
        if (Status != PayrollBankBatchStatus.Generated)
            throw new InvalidOperationException("Only a generated batch can be marked submitted.");

        Status = PayrollBankBatchStatus.Submitted;
    }

    public void MarkReconciled(bool isPartial)
    {
        if (Status != PayrollBankBatchStatus.Submitted)
            throw new InvalidOperationException("Only a submitted batch can be reconciled.");

        Status = isPartial ? PayrollBankBatchStatus.PartiallyReconciled : PayrollBankBatchStatus.Reconciled;
    }
}
