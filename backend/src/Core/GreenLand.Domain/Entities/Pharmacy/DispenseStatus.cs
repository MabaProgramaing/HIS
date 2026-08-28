namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The dispense document's state (spec §24). <see cref="PendingStockCommit"/> and
/// <see cref="FailedStockCommit"/> exist because the spec forbids marking a dispense final without a
/// reconciled Inventory movement (§51): a stock call that fails leaves an explicit recovery state
/// rather than a dispense that claims stock left the shelf when it did not.
/// </summary>
public enum DispenseStatus
{
    Draft = 1,
    PendingStockCommit = 2,
    FailedStockCommit = 3,
    Finalized = 4,
    PartiallyFinalized = 5,
    Cancelled = 6,
    Reversed = 7,
}
