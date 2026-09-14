using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Domain.Events.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Integration;

// The post-commit path for each Inventory domain event: one handler per event, each handing the
// event to IDomainEventOutboxPublisher. Since HIS-049 the outbox row itself is
// staged earlier, by <c>OutboxSavingChangesInterceptor</c> (shared with pharmacy since HIS-059) in the same SaveChanges as the
// aggregate, and the publisher only delivers in-process and marks that row; these handlers are the
// fallback for an event raised outside a tracked aggregate, where the publisher builds the envelope
// and stages the row itself. The envelope shapes live in InventoryIntegrationEnvelopes
// so both paths use one function per event.

public sealed class PurchaseOrderSubmittedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<PurchaseOrderSubmittedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderSubmittedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PurchaseOrderApprovedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<PurchaseOrderApprovedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderApprovedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class GoodsReceivedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<GoodsReceivedDomainEvent>>
{
    public Task Handle(DomainEventNotification<GoodsReceivedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PartialReceiptRecordedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<PartialReceiptRecordedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PartialReceiptRecordedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ReceiptDiscrepancyDetectedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ReceiptDiscrepancyDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReceiptDiscrepancyDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityInspectionCompletedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityInspectionCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityInspectionCompletedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityInspectionReversedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityInspectionReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityInspectionReversedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityAcceptedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityAcceptedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityAcceptedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QualityRejectedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<QualityRejectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityRejectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockQuarantinedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockQuarantinedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockQuarantinedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class QuarantineReleasedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<QuarantineReleasedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QuarantineReleasedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class SupplierReturnCompletedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<SupplierReturnCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<SupplierReturnCompletedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class GoodsReceiptReadyForMatchingToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<GoodsReceiptReadyForMatchingDomainEvent>>
{
    public Task Handle(DomainEventNotification<GoodsReceiptReadyForMatchingDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockReservedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockReservedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockReservedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ReservationReleasedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ReservationReleasedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReservationReleasedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class DepartmentRequisitionSubmittedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockIssuedToDepartmentToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockIssuedToDepartmentDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockIssuedToDepartmentDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class TransferDiscrepancyDetectedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<TransferDiscrepancyDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TransferDiscrepancyDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class MinimumShelfLifeViolationToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ProcedureMaterialsReservedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProcedureMaterialsReservedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProcedureMaterialsReservedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PatientItemConsumedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<PatientItemConsumedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PatientItemConsumedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PatientItemConsumptionReversedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<PatientItemConsumptionReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PatientItemConsumptionReversedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class UnusedItemReturnedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<UnusedItemReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<UnusedItemReturnedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockReturnedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockReturnedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockIssuedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockIssuedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockIssuedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockTransferredToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockTransferredDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockTransferredDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockLowDetectedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockLowDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockLowDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class CycleCountCompletedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<CycleCountCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<CycleCountCompletedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class StockDisposedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockDisposedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockDisposedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class ProductRecallActivatedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProductRecallActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallActivatedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ProductRecallClosedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProductRecallClosedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallClosedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ProductRecallCancelledToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ProductRecallCancelledDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallCancelledDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class ConsignmentStockConsumedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ConsignmentStockConsumedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ConsignmentStockConsumedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class KanbanBinEmptiedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<KanbanBinEmptiedDomainEvent>>
{
    public Task Handle(DomainEventNotification<KanbanBinEmptiedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class TemperatureExcursionDetectedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<TemperatureExcursionDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TemperatureExcursionDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class TemperatureExcursionReviewedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<TemperatureExcursionReviewedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TemperatureExcursionReviewedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}


public sealed class InventoryAdjustedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<InventoryAdjustedDomainEvent>>
{
    public Task Handle(DomainEventNotification<InventoryAdjustedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ShipmentDelayedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ShipmentDelayedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ShipmentDelayedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

// ---- Costing, contracts, planning and expiry (phases 1-4) ---------------------------------------

public sealed class InventoryCostPostedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<InventoryCostPostedDomainEvent>>
{
    public Task Handle(DomainEventNotification<InventoryCostPostedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class SupplierContractActivatedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<SupplierContractActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<SupplierContractActivatedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class PurchaseOrderPriceVarianceToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<PurchaseOrderPriceVarianceDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderPriceVarianceDetectedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ReplenishmentSuggestedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ReplenishmentSuggestedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReplenishmentSuggestedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockExpiringSoonToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockExpiringSoonDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockExpiringSoonDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class StockExpiredToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<StockExpiredDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockExpiredDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class AdvanceShippingNoticeAnnouncedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<AdvanceShippingNoticeAnnouncedDomainEvent>>
{
    public Task Handle(DomainEventNotification<AdvanceShippingNoticeAnnouncedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class AdvanceShippingNoticeReceivedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<AdvanceShippingNoticeReceivedDomainEvent>>
{
    public Task Handle(DomainEventNotification<AdvanceShippingNoticeReceivedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}
