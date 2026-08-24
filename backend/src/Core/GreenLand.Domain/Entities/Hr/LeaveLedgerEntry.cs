using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One immutable leave-balance movement (spec §48) -- append-only, no Update/Delete, the same
/// discipline already applied to <see cref="RawAttendanceTransaction"/> and <see cref="RosterEntryChangeLog"/>.
/// <see cref="Amount"/> is a non-negative magnitude for every <see cref="LeaveLedgerEntryType"/> except
/// <see cref="LeaveLedgerEntryType.Adjustment"/>, matching <see cref="LeaveBalance.Apply"/>'s own rule.
/// <see cref="ReferenceType"/>/<see cref="ReferenceId"/> is the same generic link shape
/// <see cref="EmployeeDocument"/> already uses -- typically "LeaveRequest"/its id, so every reservation/
/// consumption/release entry traces back to the request that caused it.</summary>
public sealed class LeaveLedgerEntry : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid LeaveTypeId { get; private set; }

    public int PolicyYear { get; private set; }

    public LeaveLedgerEntryType EntryType { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public string? ReferenceType { get; private set; }

    public Guid? ReferenceId { get; private set; }

    public string? Notes { get; private set; }

    private LeaveLedgerEntry()
    {
    }

    public static LeaveLedgerEntry Create(
        Guid employeeId,
        Guid leaveTypeId,
        int policyYear,
        LeaveLedgerEntryType entryType,
        decimal amount,
        DateOnly effectiveDate,
        string? referenceType,
        Guid? referenceId,
        string? notes)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (leaveTypeId == Guid.Empty)
            throw new ArgumentException("Leave type is required.", nameof(leaveTypeId));

        if (entryType != LeaveLedgerEntryType.Adjustment && amount < 0)
            throw new ArgumentException("Ledger amounts are posted as a non-negative magnitude for every type except Adjustment.", nameof(amount));

        return new LeaveLedgerEntry
        {
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            PolicyYear = policyYear,
            EntryType = entryType,
            Amount = amount,
            EffectiveDate = effectiveDate,
            ReferenceType = string.IsNullOrWhiteSpace(referenceType) ? null : referenceType.Trim(),
            ReferenceId = referenceId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }
}
