using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The Accounting Integration output for one locked <see cref="PayrollRun"/> (spec §58) -- a
/// correct, queryable/exportable journal a human keys into a real GL, not an actual posted transaction
/// (no GL/accounting system exists anywhere in this build to post into).</summary>
public sealed class PayrollJournalEntry : AuditableEntity
{
    public Guid PayrollRunId { get; private set; }

    public DateTimeOffset PostedAt { get; private set; }

    private PayrollJournalEntry()
    {
    }

    public static PayrollJournalEntry Create(Guid payrollRunId, DateTimeOffset postedAt)
    {
        if (payrollRunId == Guid.Empty)
            throw new ArgumentException("Payroll run is required.", nameof(payrollRunId));

        return new PayrollJournalEntry
        {
            PayrollRunId = payrollRunId,
            PostedAt = postedAt
        };
    }
}
