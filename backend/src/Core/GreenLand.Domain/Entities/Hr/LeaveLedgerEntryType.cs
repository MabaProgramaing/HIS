namespace GreenLand.Domain.Entities.Hr;

/// <summary>The kind of movement one append-only <see cref="LeaveLedgerEntry"/> row represents (spec §48)
/// -- every one of these also updates exactly one <see cref="LeaveBalance"/> bucket via
/// <see cref="LeaveBalance.Apply"/>, so the ledger and the balance can never drift apart.</summary>
public enum LeaveLedgerEntryType
{
    OpeningBalance = 1,
    Accrual = 2,
    Consumption = 3,
    Reservation = 4,
    ReservationRelease = 5,
    Adjustment = 6,
    Expiry = 7,
    Encashment = 8,
    CarryForward = 9
}
