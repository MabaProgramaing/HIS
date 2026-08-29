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
    public const string QualityInspectionCompleted = "Inventory.QualityInspection.Completed.v1";
    public const string QualityAccepted = "Inventory.QualityInspection.Accepted.v1";
    public const string QualityRejected = "Inventory.QualityInspection.Rejected.v1";
    public const string StockQuarantined = "Inventory.Stock.Quarantined.v1";
    public const string QuarantineReleased = "Inventory.Stock.QuarantineReleased.v1";
    public const string SupplierReturnCompleted = "Inventory.SupplierReturn.Completed.v1";
    public const string GoodsReceiptReadyForMatching = "Inventory.GoodsReceipt.ReadyForMatching.v1";
    public const string StockReserved = "Inventory.Stock.Reserved.v1";
    public const string ReservationReleased = "Inventory.Stock.ReservationReleased.v1";
    public const string DepartmentRequisitionSubmitted = "Inventory.DepartmentRequisition.Submitted.v1";
    public const string StockIssuedToDepartment = "Inventory.Stock.IssuedToDepartment.v1";
    public const string TransferDiscrepancyDetected = "Inventory.StockTransfer.DiscrepancyDetected.v1";
    public const string MinimumShelfLifeViolationDetected = "Inventory.Stock.MinimumShelfLifeViolation.v1";
    public const string ProcedureMaterialsReserved = "Inventory.Procedure.MaterialsReserved.v1";
    public const string PatientItemConsumed = "Inventory.Patient.ItemConsumed.v1";
    public const string PatientItemConsumptionReversed = "Inventory.Patient.ItemConsumptionReversed.v1";
    public const string UnusedItemReturned = "Inventory.Patient.UnusedItemReturned.v1";
    public const string StockReturned = "Inventory.Stock.Returned.v1";

    /// <summary>Irreversible: the goods are gone. Finance write-off and waste reporting consume this.</summary>
    public const string StockDisposed = "Inventory.Stock.Disposed.v1";

    /// <summary>The event clinical systems act on: a batch is recalled, and patients may have had it.</summary>
    public const string ProductRecallActivated = "Inventory.Recall.Activated.v1";

    public const string ProductRecallClosed = "Inventory.Recall.Closed.v1";

    public const string ProductRecallCancelled = "Inventory.Recall.Cancelled.v1";

    /// <summary>Ownership passed from supplier to hospital; this is what creates the payable.</summary>
    public const string ConsignmentStockConsumed = "Inventory.Consignment.StockConsumed.v1";

    /// <summary>The kanban signal itself: a bin ran dry and needs refilling.</summary>
    public const string KanbanBinEmptied = "Inventory.Kanban.BinEmptied.v1";

    /// <summary>Time-critical: the value of knowing a fridge has failed decays by the minute.</summary>
    public const string TemperatureExcursionDetected = "Inventory.ColdChain.ExcursionDetected.v1";

    public const string TemperatureExcursionReviewed = "Inventory.ColdChain.ExcursionReviewed.v1";

    /// <summary>A posted stock correction. Finance carries the value impact on its own books.</summary>
    public const string InventoryAdjusted = "Inventory.Adjustment.Posted.v1";

    /// <summary>The supplier confirmed a date later than the one asked for; feeds supplier scoring.</summary>
    public const string ShipmentDelayed = "Inventory.PurchaseOrder.ShipmentDelayed.v1";
    public const string StockIssued = "Inventory.Stock.Issued.v1";
    public const string StockTransferred = "Inventory.Stock.Transferred.v1";
    public const string StockLowDetected = "Inventory.Stock.LowDetected.v1";
    public const string StockOutDetected = "Inventory.Stock.OutDetected.v1";
    public const string CycleCountCompleted = "Inventory.CycleCount.Completed.v1";

    public const int SchemaVersion = 1;
}
