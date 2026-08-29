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

public static class DispenseStatuses
{
    /// <summary>
    /// Whether the medication actually left the pharmacy. A partial fill counts: the patient has the
    /// doses in hand, and any report that only looks at <see cref="DispenseStatus.Finalized"/> quietly
    /// omits every inpatient supply, which is partial by design (spec §25).
    /// </summary>
    public static bool IsDispensed(this DispenseStatus status) =>
        status is DispenseStatus.Finalized or DispenseStatus.PartiallyFinalized;
}
