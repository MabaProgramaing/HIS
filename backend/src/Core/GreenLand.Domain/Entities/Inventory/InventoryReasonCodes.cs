namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Reason codes stamped on ledger rows that other modules need to recognise by value. Kept in one
/// place so the module that writes a code and the module that reacts to it cannot drift apart.
/// </summary>
public static class InventoryReasonCodes
{
    /// <summary>The outbound leg that takes a voided goods receipt's stock back out.</summary>
    public const string GoodsReceiptVoid = "GOODS_RECEIPT_VOID";

    /// <summary>Stock sent back to a supplier.</summary>
    public const string SupplierReturn = "SUPPLIER_RETURN";
}
