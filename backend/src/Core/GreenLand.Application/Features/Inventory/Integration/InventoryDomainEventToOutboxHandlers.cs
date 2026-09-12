using GreenLand.Application.Common.Events;
using GreenLand.Domain.Events.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Integration;

// The post-commit path for each Inventory domain event: one handler per event, each handing the
// event to IInventoryIntegrationPublisher. Since HIS-049 the outbox row itself is
// staged earlier, by <c>InventoryOutboxSavingChangesInterceptor</c> in the same SaveChanges as the
// aggregate, and the publisher only delivers in-process and marks that row; these handlers are the
// fallback for an event raised outside a tracked aggregate, where the publisher builds the envelope
// and stages the row itself. The envelope shapes live in InventoryIntegrationEnvelopes
// so both paths use one function per event.

public sealed class PurchaseOrderSubmittedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<PurchaseOrderSubmittedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderSubmittedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PurchaseOrderApprovedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<PurchaseOrderApprovedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderApprovedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class GoodsReceivedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<GoodsReceivedDomainEvent>>
{
    public Task Handle(DomainEventNotification<GoodsReceivedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PartialReceiptRecordedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<PartialReceiptRecordedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PartialReceiptRecordedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ReceiptDiscrepancyDetectedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ReceiptDiscrepancyDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReceiptDiscrepancyDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityInspectionCompletedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityInspectionCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityInspectionCompletedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityInspectionReversedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityInspectionReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityInspectionReversedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityAcceptedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityAcceptedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityAcceptedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityRejectedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityRejectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityRejectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockQuarantinedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockQuarantinedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockQuarantinedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QuarantineReleasedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<QuarantineReleasedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QuarantineReleasedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class SupplierReturnCompletedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<SupplierReturnCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<SupplierReturnCompletedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class GoodsReceiptReadyForMatchingToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<GoodsReceiptReadyForMatchingDomainEvent>>
{
    public Task Handle(DomainEventNotification<GoodsReceiptReadyForMatchingDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockReservedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockReservedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockReservedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ReservationReleasedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ReservationReleasedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReservationReleasedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class DepartmentRequisitionSubmittedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockIssuedToDepartmentToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockIssuedToDepartmentDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockIssuedToDepartmentDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class TransferDiscrepancyDetectedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<TransferDiscrepancyDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TransferDiscrepancyDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class MinimumShelfLifeViolationToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ProcedureMaterialsReservedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProcedureMaterialsReservedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProcedureMaterialsReservedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PatientItemConsumedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<PatientItemConsumedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PatientItemConsumedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PatientItemConsumptionReversedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<PatientItemConsumptionReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PatientItemConsumptionReversedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class UnusedItemReturnedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<UnusedItemReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<UnusedItemReturnedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockReturnedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockReturnedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockIssuedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockIssuedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockIssuedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockTransferredToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockTransferredDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockTransferredDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockLowDetectedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockLowDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockLowDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class CycleCountCompletedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<CycleCountCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<CycleCountCompletedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class StockDisposedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockDisposedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockDisposedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class ProductRecallActivatedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProductRecallActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallActivatedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ProductRecallClosedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProductRecallClosedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallClosedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ProductRecallCancelledToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProductRecallCancelledDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallCancelledDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class ConsignmentStockConsumedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ConsignmentStockConsumedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ConsignmentStockConsumedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class KanbanBinEmptiedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<KanbanBinEmptiedDomainEvent>>
{
    public Task Handle(DomainEventNotification<KanbanBinEmptiedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class TemperatureExcursionDetectedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<TemperatureExcursionDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TemperatureExcursionDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class TemperatureExcursionReviewedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<TemperatureExcursionReviewedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TemperatureExcursionReviewedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class InventoryAdjustedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<InventoryAdjustedDomainEvent>>
{
    public Task Handle(DomainEventNotification<InventoryAdjustedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ShipmentDelayedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ShipmentDelayedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ShipmentDelayedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

// ---- Costing, contracts, planning and expiry (phases 1-4) ---------------------------------------

public sealed class InventoryCostPostedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<InventoryCostPostedDomainEvent>>
{
    public Task Handle(DomainEventNotification<InventoryCostPostedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class SupplierContractActivatedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<SupplierContractActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<SupplierContractActivatedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PurchaseOrderPriceVarianceToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<PurchaseOrderPriceVarianceDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderPriceVarianceDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ReplenishmentSuggestedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<ReplenishmentSuggestedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReplenishmentSuggestedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockExpiringSoonToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockExpiringSoonDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockExpiringSoonDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockExpiredToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockExpiredDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockExpiredDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class AdvanceShippingNoticeAnnouncedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<AdvanceShippingNoticeAnnouncedDomainEvent>>
{
    public Task Handle(DomainEventNotification<AdvanceShippingNoticeAnnouncedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class AdvanceShippingNoticeReceivedToOutboxHandler(IInventoryIntegrationPublisher publisher)
    : INotificationHandler<DomainEventNotification<AdvanceShippingNoticeReceivedDomainEvent>>
{
    public Task Handle(DomainEventNotification<AdvanceShippingNoticeReceivedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}
