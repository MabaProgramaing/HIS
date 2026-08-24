using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The current-state projection of one employee/leave-type/year's <see cref="LeaveLedgerEntry"/>
/// history (spec §48). <see cref="RemainingBalance"/> is never set directly by a caller -- <see cref="Apply"/>
/// is the only way any bucket moves, and it always moves exactly one bucket plus
/// <see cref="RemainingBalance"/> together, so the two can never be edited independently. This is the
/// concrete mechanism behind the spec's "never calculate balances from one editable number only -- maintain
/// a leave ledger": every call to <see cref="Apply"/> is paired 1:1, in the same transaction, with a
/// <see cref="LeaveLedgerEntry"/> row recording why (see <c>LeaveLedgerPoster</c> in the Application layer,
/// the only code path allowed to call both).</summary>
public sealed class LeaveBalance : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid LeaveTypeId { get; private set; }

    public int PolicyYear { get; private set; }

    public decimal OpeningBalance { get; private set; }

    public decimal AccruedToDate { get; private set; }

    public decimal AdjustedToDate { get; private set; }

    public decimal ReservedToDate { get; private set; }

    public decimal ConsumedToDate { get; private set; }

    public decimal ExpiredToDate { get; private set; }

    public decimal EncashedToDate { get; private set; }

    public decimal RemainingBalance { get; private set; }

    private LeaveBalance()
    {
    }

    public static LeaveBalance Create(Guid employeeId, Guid leaveTypeId, int policyYear, decimal openingBalance)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (leaveTypeId == Guid.Empty)
            throw new ArgumentException("Leave type is required.", nameof(leaveTypeId));

        return new LeaveBalance
        {
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            PolicyYear = policyYear,
            OpeningBalance = openingBalance,
            RemainingBalance = openingBalance
        };
    }

    /// <summary>Posts one ledger movement onto the matching bucket. <paramref name="amount"/> is a
    /// non-negative magnitude for every type except <see cref="LeaveLedgerEntryType.Adjustment"/> (an HR
    /// correction can go either direction, so it alone carries a sign); which bucket moves and how it
    /// affects <see cref="RemainingBalance"/> is determined by <paramref name="entryType"/>, not by the
    /// caller. Negative-balance policy enforcement is the caller's responsibility (it needs the matched
    /// <see cref="LeavePolicy"/>, which this entity deliberately has no reference to) -- check
    /// <see cref="LeavePolicy.AllowNegativeBalance"/>/<see cref="LeavePolicy.MaxNegativeBalanceDays"/>
    /// *before* calling this, per this codebase's guard-then-fail convention.</summary>
    public void Apply(LeaveLedgerEntryType entryType, decimal amount)
    {
        if (entryType != LeaveLedgerEntryType.Adjustment && amount < 0)
            throw new ArgumentException("Ledger amounts are posted as a non-negative magnitude for every type except Adjustment.", nameof(amount));

        switch (entryType)
        {
            case LeaveLedgerEntryType.OpeningBalance:
                throw new InvalidOperationException("Opening balance is only ever set once, via Create.");

            case LeaveLedgerEntryType.Accrual:
            case LeaveLedgerEntryType.CarryForward:
                AccruedToDate += amount;
                RemainingBalance += amount;
                break;

            case LeaveLedgerEntryType.Adjustment:
                AdjustedToDate += amount;
                RemainingBalance += amount;
                break;

            case LeaveLedgerEntryType.Reservation:
                ReservedToDate += amount;
                RemainingBalance -= amount;
                break;

            case LeaveLedgerEntryType.ReservationRelease:
                ReservedToDate -= amount;
                RemainingBalance += amount;
                break;

            case LeaveLedgerEntryType.Consumption:
                ReservedToDate -= amount;
                ConsumedToDate += amount;
                break;

            case LeaveLedgerEntryType.Expiry:
                ExpiredToDate += amount;
                RemainingBalance -= amount;
                break;

            case LeaveLedgerEntryType.Encashment:
                EncashedToDate += amount;
                RemainingBalance -= amount;
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(entryType));
        }
    }
}
