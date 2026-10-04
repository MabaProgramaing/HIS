using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Application.Features.Inventory.Integration;

/// <summary>
/// One function per Inventory domain event that maps it onto its versioned integration event
/// (spec §3.3, §4, §36): the event type, aggregate, occurred-at and a minimal string payload, with
/// the current correlation id and actor. HIS-049 pulled these out of the
/// <c>*ToOutboxHandler</c> classes so that the two places that need an envelope -- the
/// saving-changes interceptor that writes the outbox row with the aggregate, and the post-commit
/// handler that delivers in-process -- cannot drift apart.
///
/// A domain event with no entry here is not an integration event; <see cref="TryBuild"/> says so
/// and the interceptor leaves it alone.
/// </summary>
public static class InventoryIntegrationEnvelopes
{
    private static readonly Dictionary<Type, Func<IDomainEvent, ICorrelationContext, ICurrentUserService, IntegrationEvent>> Builders = new()
    {
        [typeof(PurchaseOrderSubmittedDomainEvent)] = (e, correlation, currentUser) => Build((PurchaseOrderSubmittedDomainEvent)e, correlation, currentUser),
        [typeof(PurchaseOrderApprovedDomainEvent)] = (e, correlation, currentUser) => Build((PurchaseOrderApprovedDomainEvent)e, correlation, currentUser),
        [typeof(GoodsReceivedDomainEvent)] = (e, correlation, currentUser) => Build((GoodsReceivedDomainEvent)e, correlation, currentUser),
        [typeof(PartialReceiptRecordedDomainEvent)] = (e, correlation, currentUser) => Build((PartialReceiptRecordedDomainEvent)e, correlation, currentUser),
        [typeof(ReceiptDiscrepancyDetectedDomainEvent)] = (e, correlation, currentUser) => Build((ReceiptDiscrepancyDetectedDomainEvent)e, correlation, currentUser),
        [typeof(QualityInspectionCompletedDomainEvent)] = (e, correlation, currentUser) => Build((QualityInspectionCompletedDomainEvent)e, correlation, currentUser),
        [typeof(QualityInspectionReversedDomainEvent)] = (e, correlation, currentUser) => Build((QualityInspectionReversedDomainEvent)e, correlation, currentUser),
        [typeof(QualityAcceptedDomainEvent)] = (e, correlation, currentUser) => Build((QualityAcceptedDomainEvent)e, correlation, currentUser),
        [typeof(QualityRejectedDomainEvent)] = (e, correlation, currentUser) => Build((QualityRejectedDomainEvent)e, correlation, currentUser),
        [typeof(StockQuarantinedDomainEvent)] = (e, correlation, currentUser) => Build((StockQuarantinedDomainEvent)e, correlation, currentUser),
        [typeof(QuarantineReleasedDomainEvent)] = (e, correlation, currentUser) => Build((QuarantineReleasedDomainEvent)e, correlation, currentUser),
        [typeof(SupplierReturnCompletedDomainEvent)] = (e, correlation, currentUser) => Build((SupplierReturnCompletedDomainEvent)e, correlation, currentUser),
        [typeof(GoodsReceiptReadyForMatchingDomainEvent)] = (e, correlation, currentUser) => Build((GoodsReceiptReadyForMatchingDomainEvent)e, correlation, currentUser),
        [typeof(StockReservedDomainEvent)] = (e, correlation, currentUser) => Build((StockReservedDomainEvent)e, correlation, currentUser),
        [typeof(ReservationReleasedDomainEvent)] = (e, correlation, currentUser) => Build((ReservationReleasedDomainEvent)e, correlation, currentUser),
        [typeof(DepartmentRequisitionSubmittedDomainEvent)] = (e, correlation, currentUser) => Build((DepartmentRequisitionSubmittedDomainEvent)e, correlation, currentUser),
        [typeof(StockIssuedToDepartmentDomainEvent)] = (e, correlation, currentUser) => Build((StockIssuedToDepartmentDomainEvent)e, correlation, currentUser),
        [typeof(TransferDiscrepancyDetectedDomainEvent)] = (e, correlation, currentUser) => Build((TransferDiscrepancyDetectedDomainEvent)e, correlation, currentUser),
        [typeof(MinimumShelfLifeViolationDetectedDomainEvent)] = (e, correlation, currentUser) => Build((MinimumShelfLifeViolationDetectedDomainEvent)e, correlation, currentUser),
        [typeof(ProcedureMaterialsReservedDomainEvent)] = (e, correlation, currentUser) => Build((ProcedureMaterialsReservedDomainEvent)e, correlation, currentUser),
        [typeof(PatientItemConsumedDomainEvent)] = (e, correlation, currentUser) => Build((PatientItemConsumedDomainEvent)e, correlation, currentUser),
        [typeof(PatientItemConsumptionReversedDomainEvent)] = (e, correlation, currentUser) => Build((PatientItemConsumptionReversedDomainEvent)e, correlation, currentUser),
        [typeof(UnusedItemReturnedDomainEvent)] = (e, correlation, currentUser) => Build((UnusedItemReturnedDomainEvent)e, correlation, currentUser),
        [typeof(StockReturnedDomainEvent)] = (e, correlation, currentUser) => Build((StockReturnedDomainEvent)e, correlation, currentUser),
        [typeof(StockIssuedDomainEvent)] = (e, correlation, currentUser) => Build((StockIssuedDomainEvent)e, correlation, currentUser),
        [typeof(StockTransferredDomainEvent)] = (e, correlation, currentUser) => Build((StockTransferredDomainEvent)e, correlation, currentUser),
        [typeof(StockLowDetectedDomainEvent)] = (e, correlation, currentUser) => Build((StockLowDetectedDomainEvent)e, correlation, currentUser),
        [typeof(CycleCountCompletedDomainEvent)] = (e, correlation, currentUser) => Build((CycleCountCompletedDomainEvent)e, correlation, currentUser),
        [typeof(StockDisposedDomainEvent)] = (e, correlation, currentUser) => Build((StockDisposedDomainEvent)e, correlation, currentUser),
        [typeof(ProductRecallActivatedDomainEvent)] = (e, correlation, currentUser) => Build((ProductRecallActivatedDomainEvent)e, correlation, currentUser),
        [typeof(ProductRecallClosedDomainEvent)] = (e, correlation, currentUser) => Build((ProductRecallClosedDomainEvent)e, correlation, currentUser),
        [typeof(ProductRecallCancelledDomainEvent)] = (e, correlation, currentUser) => Build((ProductRecallCancelledDomainEvent)e, correlation, currentUser),
        [typeof(ConsignmentStockConsumedDomainEvent)] = (e, correlation, currentUser) => Build((ConsignmentStockConsumedDomainEvent)e, correlation, currentUser),
        [typeof(KanbanBinEmptiedDomainEvent)] = (e, correlation, currentUser) => Build((KanbanBinEmptiedDomainEvent)e, correlation, currentUser),
        [typeof(TemperatureExcursionDetectedDomainEvent)] = (e, correlation, currentUser) => Build((TemperatureExcursionDetectedDomainEvent)e, correlation, currentUser),
        [typeof(TemperatureExcursionReviewedDomainEvent)] = (e, correlation, currentUser) => Build((TemperatureExcursionReviewedDomainEvent)e, correlation, currentUser),
        [typeof(InventoryAdjustedDomainEvent)] = (e, correlation, currentUser) => Build((InventoryAdjustedDomainEvent)e, correlation, currentUser),
        [typeof(ShipmentDelayedDomainEvent)] = (e, correlation, currentUser) => Build((ShipmentDelayedDomainEvent)e, correlation, currentUser),
        [typeof(InventoryCostPostedDomainEvent)] = (e, correlation, currentUser) => Build((InventoryCostPostedDomainEvent)e, correlation, currentUser),
        [typeof(SupplierContractActivatedDomainEvent)] = (e, correlation, currentUser) => Build((SupplierContractActivatedDomainEvent)e, correlation, currentUser),
        [typeof(PurchaseOrderPriceVarianceDetectedDomainEvent)] = (e, correlation, currentUser) => Build((PurchaseOrderPriceVarianceDetectedDomainEvent)e, correlation, currentUser),
        [typeof(ReplenishmentSuggestedDomainEvent)] = (e, correlation, currentUser) => Build((ReplenishmentSuggestedDomainEvent)e, correlation, currentUser),
        [typeof(StockExpiringSoonDomainEvent)] = (e, correlation, currentUser) => Build((StockExpiringSoonDomainEvent)e, correlation, currentUser),
        [typeof(StockExpiredDomainEvent)] = (e, correlation, currentUser) => Build((StockExpiredDomainEvent)e, correlation, currentUser),
        [typeof(AdvanceShippingNoticeAnnouncedDomainEvent)] = (e, correlation, currentUser) => Build((AdvanceShippingNoticeAnnouncedDomainEvent)e, correlation, currentUser),
        [typeof(AdvanceShippingNoticeReceivedDomainEvent)] = (e, correlation, currentUser) => Build((AdvanceShippingNoticeReceivedDomainEvent)e, correlation, currentUser),
    };

    /// <summary>Every domain event type that maps to an integration event.</summary>
    public static IReadOnlyCollection<Type> MappedEventTypes => Builders.Keys;

    public static bool TryBuild(
        IDomainEvent domainEvent,
        ICorrelationContext correlation,
        ICurrentUserService currentUser,
        [NotNullWhen(true)] out IntegrationEvent? envelope)
    {
        if (Builders.TryGetValue(domainEvent.GetType(), out var build))
        {
            envelope = build(domainEvent, correlation, currentUser);
            return true;
        }

        envelope = null;
        return false;
    }

    private static IntegrationEvent Build(PurchaseOrderSubmittedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.PurchaseOrderSubmitted, "PurchaseOrder", e.PurchaseOrderId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(PurchaseOrderApprovedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.PurchaseOrderApproved, "PurchaseOrder", e.PurchaseOrderId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(GoodsReceivedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.GoodsReceived, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(PartialReceiptRecordedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.PartialReceiptRecorded, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["openQuantity"] = e.OpenQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ReceiptDiscrepancyDetectedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ReceiptDiscrepancyDetected, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["discrepancyType"] = e.DiscrepancyType.ToString(),
                    ["description"] = e.Description,
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(QualityInspectionCompletedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.QualityInspectionCompleted, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["inspectorUserId"] = e.InspectorUserId.ToString(),
                    ["acceptedQuantity"] = e.AcceptedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["rejectedQuantity"] = e.RejectedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["allReceiptLinesInspected"] = e.AllReceiptLinesInspected ? "true" : "false",
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(QualityInspectionReversedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.QualityInspectionReversed, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["goodsReceiptNumber"] = e.GoodsReceiptNumber,
                    ["acceptedQuantityReversed"] = e.AcceptedQuantityReversed.ToString(CultureInfo.InvariantCulture),
                    ["rejectedQuantityReversed"] = e.RejectedQuantityReversed.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(QualityAcceptedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.QualityAccepted, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["acceptedQuantity"] = e.AcceptedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(QualityRejectedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.QualityRejected, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["rejectedQuantity"] = e.RejectedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockQuarantinedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.StockQuarantined, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["quarantinedQuantity"] = e.QuarantinedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(QuarantineReleasedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.QuarantineReleased, "Stock", e.ItemId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["releasedByUserId"] = e.ReleasedByUserId.ToString(),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(SupplierReturnCompletedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.SupplierReturnCompleted, "SupplierReturn", e.SupplierReturnId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["goodsReceiptId"] = e.GoodsReceiptId?.ToString() ?? string.Empty,
                    ["purchaseOrderId"] = e.PurchaseOrderId?.ToString() ?? string.Empty,
                    ["totalQuantity"] = e.TotalQuantity.ToString(CultureInfo.InvariantCulture),
                    ["totalValue"] = e.TotalValue?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(GoodsReceiptReadyForMatchingDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.GoodsReceiptReadyForMatching, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["acceptedQuantity"] = e.AcceptedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockReservedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.StockReserved, "StockReservation", e.ReservationId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["reservationType"] = e.ReservationType,
                    ["holdsStock"] = e.HoldsStock ? "true" : "false",
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ReservationReleasedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ReservationReleased, "StockReservation", e.ReservationId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["releasedQuantity"] = e.ReleasedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["expired"] = e.Expired ? "true" : "false",
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(DepartmentRequisitionSubmittedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.DepartmentRequisitionSubmitted, "DepartmentRequisition", e.DepartmentRequisitionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["requestingWarehouseId"] = e.RequestingWarehouseId.ToString(),
                    ["supplyingWarehouseId"] = e.SupplyingWarehouseId.ToString(),
                    ["priority"] = e.Priority,
                    ["totalRequestedQuantity"] = e.TotalRequestedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockIssuedToDepartmentDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.StockIssuedToDepartment, "DepartmentRequisition", e.DepartmentRequisitionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplyingWarehouseId"] = e.SupplyingWarehouseId.ToString(),
                    ["requestingWarehouseId"] = e.RequestingWarehouseId.ToString(),
                    ["issuedQuantity"] = e.IssuedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["hasBackorder"] = e.HasBackorder ? "true" : "false",
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(TransferDiscrepancyDetectedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.TransferDiscrepancyDetected, "StockTransfer", e.StockTransferId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["sourceWarehouseId"] = e.SourceWarehouseId.ToString(),
                    ["destinationWarehouseId"] = e.DestinationWarehouseId.ToString(),
                    ["dispatchedQuantity"] = e.DispatchedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["receivedQuantity"] = e.ReceivedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["varianceQuantity"] = e.VarianceQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(MinimumShelfLifeViolationDetectedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.MinimumShelfLifeViolationDetected, "Stock", e.ItemId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["lotNumber"] = e.LotNumber ?? string.Empty,
                    ["expiryDate"] = e.ExpiryDate?.ToString("yyyy-MM-dd") ?? string.Empty,
                    ["remainingShelfLifeDays"] = e.RemainingShelfLifeDays.ToString(CultureInfo.InvariantCulture),
                    ["requiredShelfLifeDays"] = e.RequiredShelfLifeDays.ToString(CultureInfo.InvariantCulture),
                    ["blocked"] = e.Blocked ? "true" : "false",
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ProcedureMaterialsReservedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ProcedureMaterialsReserved, "ProcedureTemplate", e.ProcedureTemplateId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["procedureCode"] = e.ProcedureCode,
                    ["procedureReferenceId"] = e.ProcedureReferenceId?.ToString() ?? string.Empty,
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["reservedLineCount"] = e.ReservedLineCount.ToString(CultureInfo.InvariantCulture),
                    ["totalReservedQuantity"] = e.TotalReservedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(PatientItemConsumedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.PatientItemConsumed, "PatientConsumption", e.PatientConsumptionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["sourceWarehouseId"] = e.SourceWarehouseId.ToString(),
                    ["patientId"] = e.PatientId?.ToString() ?? string.Empty,
                    ["procedureId"] = e.ProcedureId?.ToString() ?? string.Empty,
                    ["source"] = e.Source,
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(PatientItemConsumptionReversedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.PatientItemConsumptionReversed, "PatientConsumption", e.PatientConsumptionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["sourceWarehouseId"] = e.SourceWarehouseId.ToString(),
                    ["patientId"] = e.PatientId?.ToString() ?? string.Empty,
                    ["returnedToStock"] = e.ReturnedToStock ? "true" : "false",
                    ["reason"] = e.Reason,
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(UnusedItemReturnedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.UnusedItemReturned, "PatientConsumption", e.PatientConsumptionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["patientId"] = e.PatientId?.ToString() ?? string.Empty,
                    ["procedureId"] = e.ProcedureId?.ToString() ?? string.Empty,
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockReturnedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.StockReturned, "ReturnTransaction", e.ReturnTransactionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["returnType"] = e.ReturnType,
                    ["itemId"] = e.ItemId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["disposition"] = e.Disposition,
                    ["targetStatus"] = e.TargetStatus,
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockIssuedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        var payload = new Dictionary<string, string>
        {
            ["itemId"] = e.ItemId.ToString(),
            ["warehouseId"] = e.WarehouseId.ToString(),
            ["quantity"] = e.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        if (e.DestinationWarehouseId is { } dest)
            payload["destinationWarehouseId"] = dest.ToString();

        return Envelope.Build(InventoryEventTypes.StockIssued, "InventoryTransaction", e.InventoryTransactionId, e.OccurredOn,
                payload, correlation, currentUser);
    }

    private static IntegrationEvent Build(StockTransferredDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.StockTransferred, "WarehouseTransfer", e.WarehouseTransferId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["sourceWarehouseId"] = e.SourceWarehouseId.ToString(),
                    ["destinationWarehouseId"] = e.DestinationWarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockLowDetectedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(
                e.IsStockOut ? InventoryEventTypes.StockOutDetected : InventoryEventTypes.StockLowDetected,
                "Item", e.ItemId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["availableQuantity"] = e.AvailableQuantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["reorderPoint"] = e.ReorderPoint.ToString(System.Globalization.CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(CycleCountCompletedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.CycleCountCompleted, "CycleCount", e.CycleCountId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(),
                    ["varianceLineCount"] = e.VarianceLineCount.ToString(),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockDisposedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.StockDisposed, "DisposalRequest", e.DisposalRequestId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["reason"] = e.Reason,
                    ["method"] = e.Method,
                    ["disposedAt"] = e.DisposedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ProductRecallActivatedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ProductRecallActivated, "ProductRecall", e.ProductRecallId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["source"] = e.Source,
                    ["classification"] = e.Classification,
                    ["reason"] = e.Reason,
                    ["activatedAt"] = e.ActivatedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ProductRecallClosedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ProductRecallClosed, "ProductRecall", e.ProductRecallId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["totalQuantityBlocked"] = e.TotalQuantityBlocked.ToString(CultureInfo.InvariantCulture),
                    ["closedAt"] = e.ClosedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ProductRecallCancelledDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ProductRecallCancelled, "ProductRecall", e.ProductRecallId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ConsignmentStockConsumedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ConsignmentStockConsumed, "ConsignmentConsumption", e.ConsignmentConsumptionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["consignmentAgreementId"] = e.ConsignmentAgreementId.ToString(),
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["unitPrice"] = e.UnitPrice.ToString(CultureInfo.InvariantCulture),
                    ["currencyCode"] = e.CurrencyCode,
                    ["totalValue"] = e.TotalValue.ToString(CultureInfo.InvariantCulture),
                    ["consumedAt"] = e.ConsumedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(KanbanBinEmptiedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.KanbanBinEmptied, "KanbanBin", e.KanbanBinId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["stockParLevelId"] = e.StockParLevelId.ToString(),
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["locationId"] = e.LocationId?.ToString() ?? string.Empty,
                    ["binCode"] = e.BinCode,
                    ["binQuantity"] = e.BinQuantity.ToString(CultureInfo.InvariantCulture),
                    ["emptiedAt"] = e.EmptiedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(TemperatureExcursionDetectedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.TemperatureExcursionDetected, "TemperatureReading", e.TemperatureReadingId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["locationId"] = e.LocationId?.ToString() ?? string.Empty,
                    ["temperatureCelsius"] = e.TemperatureCelsius.ToString(CultureInfo.InvariantCulture),
                    ["minAllowedCelsius"] = e.MinAllowedCelsius?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    ["maxAllowedCelsius"] = e.MaxAllowedCelsius?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    ["readingAt"] = e.ReadingAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(TemperatureExcursionReviewedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.TemperatureExcursionReviewed, "TemperatureExcursion", e.TemperatureExcursionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["locationId"] = e.LocationId?.ToString() ?? string.Empty,
                    ["stockIsUsable"] = e.StockIsUsable ? "true" : "false",
                    ["peakTemperatureCelsius"] = e.PeakTemperatureCelsius.ToString(CultureInfo.InvariantCulture),
                    ["durationMinutes"] = e.DurationMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    ["reviewedAt"] = e.ReviewedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(InventoryAdjustedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.InventoryAdjusted, "InventoryAdjustment", e.InventoryAdjustmentId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(CultureInfo.InvariantCulture),
                    ["totalValueImpact"] = e.TotalValueImpact.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ShipmentDelayedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ShipmentDelayed, "PurchaseOrder", e.PurchaseOrderId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["purchaseOrderLineId"] = e.PurchaseOrderLineId.ToString(),
                    ["requestedDate"] = e.RequestedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["confirmedDate"] = e.ConfirmedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["delayDays"] = e.DelayDays.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(InventoryCostPostedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        var payload = new Dictionary<string, string>
        {
            ["warehouseId"] = e.WarehouseId.ToString(),
            ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
            ["unitCost"] = e.UnitCost.ToString(CultureInfo.InvariantCulture),
            ["resultingAverageUnitCost"] = e.ResultingAverageUnitCost.ToString(CultureInfo.InvariantCulture),
            ["direction"] = e.Direction.ToString(),
            ["currencyCode"] = e.CurrencyCode,
        };

        // InventoryCostToJournalHandler cannot tell consumption from a write-off, a count loss, a receipt
        // void or a transfer leg without these, and books each to a different account.
        if (e.TransactionType is { } transactionType)
            payload["transactionType"] = transactionType.ToString();

        if (!string.IsNullOrWhiteSpace(e.ReasonCode))
            payload["reasonCode"] = e.ReasonCode;

        return Envelope.Build(InventoryEventTypes.InventoryCostPosted, "Item", e.ItemId, e.OccurredOn, payload,
                correlation, currentUser);
    }

    private static IntegrationEvent Build(SupplierContractActivatedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.SupplierContractActivated, "SupplierContract", e.ContractId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["contractNumber"] = e.ContractNumber,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["effectiveFrom"] = e.EffectiveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["effectiveTo"] = e.EffectiveTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(PurchaseOrderPriceVarianceDetectedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(
                InventoryEventTypes.PurchaseOrderPriceVarianceDetected, "PurchaseOrder", e.PurchaseOrderId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.PurchaseOrderNumber,
                    ["lineId"] = e.PurchaseOrderLineId.ToString(),
                    ["itemId"] = e.ItemId.ToString(),
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["contractId"] = e.ContractId.ToString(),
                    ["contractNumber"] = e.ContractNumber,
                    ["contractPrice"] = e.ContractPrice.ToString(CultureInfo.InvariantCulture),
                    ["orderedPrice"] = e.OrderedPrice.ToString(CultureInfo.InvariantCulture),
                    ["variancePercent"] = e.VariancePercent.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(ReplenishmentSuggestedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ReplenishmentSuggested, "ReplenishmentSuggestion", e.SuggestionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["action"] = e.Action,
                    ["suggestedQuantity"] = e.SuggestedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockExpiringSoonDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ItemExpiringSoon, "StockLot", e.StockLotId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["lotNumber"] = e.LotNumber ?? string.Empty,
                    ["expiryDate"] = e.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["daysRemaining"] = e.DaysRemaining.ToString(CultureInfo.InvariantCulture),
                    ["quantityAtRisk"] = e.QuantityAtRisk.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(StockExpiredDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.ItemExpired, "StockLot", e.StockLotId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["lotNumber"] = e.LotNumber ?? string.Empty,
                    ["expiryDate"] = e.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["quantityExpired"] = e.QuantityExpired.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(AdvanceShippingNoticeAnnouncedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.AdvanceShippingNoticeAnnounced, "AdvanceShippingNotice", e.AdvanceShippingNoticeId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["expectedArrivalDate"] = e.ExpectedArrivalDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["lineCount"] = e.LineCount.ToString(CultureInfo.InvariantCulture),
                    ["totalAnnouncedQuantity"] = e.TotalAnnouncedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser);
    }

    private static IntegrationEvent Build(AdvanceShippingNoticeReceivedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        return Envelope.Build(InventoryEventTypes.AdvanceShippingNoticeReceived, "AdvanceShippingNotice", e.AdvanceShippingNoticeId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                },
                correlation, currentUser);
    }

    private static class Envelope
    {
        public static IntegrationEvent Build(
            string eventType,
            string aggregateType,
            Guid aggregateId,
            DateTimeOffset occurredAt,
            IReadOnlyDictionary<string, string> payload,
            ICorrelationContext correlation,
            ICurrentUserService currentUser) =>
            new(
                EventId: Guid.CreateVersion7(),
                EventType: eventType,
                SchemaVersion: InventoryEventTypes.SchemaVersion,
                OccurredAt: occurredAt,
                AggregateType: aggregateType,
                AggregateId: aggregateId,
                CorrelationId: correlation.CorrelationId,
                Payload: payload,
                CausationId: correlation.CausationId,
                ActorId: currentUser.UserId);
    }
}

/// <summary>The inventory table, as the shared outbox interceptor and publisher see it (HIS-059).</summary>
public sealed class InventoryEnvelopeSource : IIntegrationEnvelopeSource
{
    public IReadOnlyCollection<Type> MappedEventTypes => InventoryIntegrationEnvelopes.MappedEventTypes;

    public bool TryBuild(IDomainEvent domainEvent, ICorrelationContext correlation, ICurrentUserService currentUser, out StagedIntegrationEvent? staged)
    {
        if (InventoryIntegrationEnvelopes.TryBuild(domainEvent, correlation, currentUser, out var envelope))
        {
            staged = new StagedIntegrationEvent(envelope);
            return true;
        }

        staged = null;
        return false;
    }
}
