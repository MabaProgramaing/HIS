namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Lifecycle of a return document (spec §28). Mirrors the dispense's stock-commit shape for the same
/// reason: a return is not complete until Inventory has actually taken the quantity back or recorded
/// its destruction.
/// </summary>
public enum PharmacyReturnStatus
{
    Draft = 1,
    PendingStockCommit = 2,
    FailedStockCommit = 3,
    Completed = 4,
    Cancelled = 5,
}
