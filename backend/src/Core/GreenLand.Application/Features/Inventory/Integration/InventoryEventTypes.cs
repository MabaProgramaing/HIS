namespace GreenLand.Application.Features.Inventory.Integration;

/// <summary>
/// Stable versioned integration-event names for the Inventory module (spec §4.1, §36). Consumers
/// (the future shared Workflow/Notification platform, Finance, analytics) bind to these; the schema
/// they carry is governed as a contract and evolves via the version suffix.
/// </summary>
public static class InventoryEventTypes
{
    public const string PurchaseOrderSubmitted = "Inventory.PurchaseOrder.Submitted.v1";
    public const string PurchaseOrderApproved = "Inventory.PurchaseOrder.Approved.v1";
    public const string GoodsReceived = "Inventory.GoodsReceipt.Received.v1";
    public const string PartialReceiptRecorded = "Inventory.GoodsReceipt.PartiallyReceived.v1";
    public const string ReceiptDiscrepancyDetected = "Inventory.GoodsReceipt.DiscrepancyDetected.v1";
    public const string StockIssued = "Inventory.Stock.Issued.v1";
    public const string StockTransferred = "Inventory.Stock.Transferred.v1";
    public const string StockLowDetected = "Inventory.Stock.LowDetected.v1";
    public const string StockOutDetected = "Inventory.Stock.OutDetected.v1";
    public const string CycleCountCompleted = "Inventory.CycleCount.Completed.v1";

    public const int SchemaVersion = 1;
}
