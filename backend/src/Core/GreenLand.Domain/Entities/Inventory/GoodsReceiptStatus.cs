namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Lifecycle of a goods receipt (spec §6.7). Under the received-not-available rule a receipt lands
/// in <see cref="PendingInspection"/>, not straight into usable stock; quality inspection (P55)
/// walks it through <see cref="PartiallyInspected"/> to <see cref="Inspected"/>.
/// </summary>
public enum GoodsReceiptStatus
{
    Posted = 1,
    Voided = 2,
    PendingInspection = 3,
    PartiallyInspected = 4,
    Inspected = 5,
}
