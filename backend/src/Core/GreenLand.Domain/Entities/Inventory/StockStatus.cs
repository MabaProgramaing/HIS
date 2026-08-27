namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// The availability state of a quantity of stock (spec §9.1). On Hand does not imply Available:
/// only <see cref="Available"/> stock can be freely allocated. <see cref="Reserved"/> is physically
/// present but earmarked; every other value is "unavailable" and excluded from Available quantity
/// (spec §9.2, §16.2).
/// </summary>
public enum StockStatus
{
    Available = 1,
    Reserved = 2,
    Quarantine = 3,
    PendingInspection = 4,
    Damaged = 5,
    Expired = 6,
    Rejected = 7,
    InTransit = 8,
    RecallHold = 9,
}

public static class StockStatusExtensions
{
    /// <summary>True when stock in this status counts toward the "unavailable" bucket (spec §16.2).</summary>
    public static bool IsUnavailable(this StockStatus status) =>
        status is not (StockStatus.Available or StockStatus.Reserved);
}
