using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The Accounting Integration output for one locked <see cref="PayrollRun"/> (spec §58) -- a
/// correct, queryable/exportable journal a human keys into a real GL, not an actual posted transaction.
/// CORRECTED (HIS-231): this used to say "no GL/accounting system exists anywhere in this build to post
/// into", which has not been true since Billing shipped Account, JournalEntry and FiscalPeriod. A ledger
/// exists; whether payroll should post INTO it is undecided and tracked, and nothing here posts anything.
/// <see cref="BatchNumber"/> is a
/// real, human-citable reference (spec §48 financial-controls gap-analysis finding -- this entry previously
/// had no batch/status/integrity concept at all), generated the same way <c>PayrollBankBatch.BatchNumber</c>
/// already is. <see cref="Checksum"/> is a SHA-256 hash over the entry's own deterministic content (run id
/// plus every account/debit/credit line, sorted) -- computed once at generation time so a later comparison
/// can detect whether the underlying <see cref="PayrollJournalLine"/> rows were ever tampered with after the
/// fact, the same "detect drift after the fact" role <see cref="EmployeeDocument.Sha256Hash"/> already plays
/// for uploaded files.</summary>
public sealed class PayrollJournalEntry : AuditableEntity
{
    public Guid PayrollRunId { get; private set; }

    public string BatchNumber { get; private set; } = null!;

    public string Checksum { get; private set; } = null!;

    public PayrollJournalEntryStatus Status { get; private set; }

    public DateTimeOffset PostedAt { get; private set; }

    public DateTimeOffset? ExportedAt { get; private set; }

    private PayrollJournalEntry()
    {
    }

    public static PayrollJournalEntry Create(Guid payrollRunId, string batchNumber, string checksum, DateTimeOffset postedAt)
    {
        if (payrollRunId == Guid.Empty)
            throw new ArgumentException("Payroll run is required.", nameof(payrollRunId));

        if (string.IsNullOrWhiteSpace(batchNumber))
            throw new ArgumentException("Batch number is required.", nameof(batchNumber));

        if (string.IsNullOrWhiteSpace(checksum))
            throw new ArgumentException("Checksum is required.", nameof(checksum));

        return new PayrollJournalEntry
        {
            PayrollRunId = payrollRunId,
            BatchNumber = batchNumber.Trim().ToUpperInvariant(),
            Checksum = checksum.Trim(),
            Status = PayrollJournalEntryStatus.Draft,
            PostedAt = postedAt
        };
    }

    /// <summary>Records that someone has actually keyed this entry into the real external GL -- the one
    /// real signal this build can capture, since there is no GL integration to post into automatically.</summary>
    public void MarkExported(DateTimeOffset exportedAt)
    {
        if (Status != PayrollJournalEntryStatus.Draft)
            throw new InvalidOperationException("Only a draft journal entry can be marked exported.");

        Status = PayrollJournalEntryStatus.Exported;
        ExportedAt = exportedAt;
    }
}
