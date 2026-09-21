using System.Globalization;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events.Inventory;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Integration;

/// <summary>
/// Bridges each Inventory domain event onto the integration boundary (spec §3.3, §4, §36): builds
/// the versioned <see cref="IntegrationEvent"/> envelope with the current correlation id and hands
/// it to <see cref="IIntegrationEventPublisher"/>, which stages an outbox row in the same
/// transaction and dispatches in-process. Domain code stays free of transport concerns.
///
/// Runs inside the originating command's transaction: the domain-event interceptor dispatches these
/// notifications after SaveChanges but before the pipeline's TransactionBehavior commits.
/// </summary>
internal static class Envelope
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

public sealed class PurchaseOrderSubmittedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PurchaseOrderSubmittedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.PurchaseOrderSubmitted, "PurchaseOrder", e.PurchaseOrderId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class PurchaseOrderApprovedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PurchaseOrderApprovedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseOrderApprovedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.PurchaseOrderApproved, "PurchaseOrder", e.PurchaseOrderId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class GoodsReceivedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<GoodsReceivedDomainEvent>>
{
    public Task Handle(DomainEventNotification<GoodsReceivedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.GoodsReceived, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class PartialReceiptRecordedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PartialReceiptRecordedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PartialReceiptRecordedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.PartialReceiptRecorded, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["openQuantity"] = e.OpenQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ReceiptDiscrepancyDetectedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ReceiptDiscrepancyDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReceiptDiscrepancyDetectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ReceiptDiscrepancyDetected, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["discrepancyType"] = e.DiscrepancyType.ToString(),
                    ["description"] = e.Description,
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class QualityInspectionCompletedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<QualityInspectionCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityInspectionCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.QualityInspectionCompleted, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["inspectorUserId"] = e.InspectorUserId.ToString(),
                    ["acceptedQuantity"] = e.AcceptedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["rejectedQuantity"] = e.RejectedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["allReceiptLinesInspected"] = e.AllReceiptLinesInspected ? "true" : "false",
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class QualityInspectionReversedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<QualityInspectionReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityInspectionReversedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.QualityInspectionReversed, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["goodsReceiptNumber"] = e.GoodsReceiptNumber,
                    ["acceptedQuantityReversed"] = e.AcceptedQuantityReversed.ToString(CultureInfo.InvariantCulture),
                    ["rejectedQuantityReversed"] = e.RejectedQuantityReversed.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class QualityAcceptedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<QualityAcceptedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityAcceptedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.QualityAccepted, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["acceptedQuantity"] = e.AcceptedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class QualityRejectedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<QualityRejectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QualityRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.QualityRejected, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["rejectedQuantity"] = e.RejectedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockQuarantinedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockQuarantinedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockQuarantinedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.StockQuarantined, "QualityInspection", e.QualityInspectionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                    ["quarantinedQuantity"] = e.QuarantinedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class QuarantineReleasedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<QuarantineReleasedDomainEvent>>
{
    public Task Handle(DomainEventNotification<QuarantineReleasedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.QuarantineReleased, "Stock", e.ItemId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["releasedByUserId"] = e.ReleasedByUserId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class SupplierReturnCompletedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<SupplierReturnCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<SupplierReturnCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.SupplierReturnCompleted, "SupplierReturn", e.SupplierReturnId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["goodsReceiptId"] = e.GoodsReceiptId?.ToString() ?? string.Empty,
                    ["purchaseOrderId"] = e.PurchaseOrderId?.ToString() ?? string.Empty,
                    ["totalQuantity"] = e.TotalQuantity.ToString(CultureInfo.InvariantCulture),
                    ["totalValue"] = e.TotalValue?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class GoodsReceiptReadyForMatchingToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<GoodsReceiptReadyForMatchingDomainEvent>>
{
    public Task Handle(DomainEventNotification<GoodsReceiptReadyForMatchingDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.GoodsReceiptReadyForMatching, "GoodsReceipt", e.GoodsReceiptId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["acceptedQuantity"] = e.AcceptedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockReservedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockReservedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockReservedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.StockReserved, "StockReservation", e.ReservationId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["reservationType"] = e.ReservationType,
                    ["holdsStock"] = e.HoldsStock ? "true" : "false",
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ReservationReleasedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ReservationReleasedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReservationReleasedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ReservationReleased, "StockReservation", e.ReservationId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["releasedQuantity"] = e.ReleasedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["expired"] = e.Expired ? "true" : "false",
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class DepartmentRequisitionSubmittedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.DepartmentRequisitionSubmitted, "DepartmentRequisition", e.DepartmentRequisitionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["requestingWarehouseId"] = e.RequestingWarehouseId.ToString(),
                    ["supplyingWarehouseId"] = e.SupplyingWarehouseId.ToString(),
                    ["priority"] = e.Priority,
                    ["totalRequestedQuantity"] = e.TotalRequestedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockIssuedToDepartmentToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockIssuedToDepartmentDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockIssuedToDepartmentDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.StockIssuedToDepartment, "DepartmentRequisition", e.DepartmentRequisitionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplyingWarehouseId"] = e.SupplyingWarehouseId.ToString(),
                    ["requestingWarehouseId"] = e.RequestingWarehouseId.ToString(),
                    ["issuedQuantity"] = e.IssuedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["hasBackorder"] = e.HasBackorder ? "true" : "false",
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class TransferDiscrepancyDetectedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<TransferDiscrepancyDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TransferDiscrepancyDetectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.TransferDiscrepancyDetected, "StockTransfer", e.StockTransferId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["sourceWarehouseId"] = e.SourceWarehouseId.ToString(),
                    ["destinationWarehouseId"] = e.DestinationWarehouseId.ToString(),
                    ["dispatchedQuantity"] = e.DispatchedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["receivedQuantity"] = e.ReceivedQuantity.ToString(CultureInfo.InvariantCulture),
                    ["varianceQuantity"] = e.VarianceQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class MinimumShelfLifeViolationToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.MinimumShelfLifeViolationDetected, "Stock", e.ItemId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ProcedureMaterialsReservedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ProcedureMaterialsReservedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProcedureMaterialsReservedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ProcedureMaterialsReserved, "ProcedureTemplate", e.ProcedureTemplateId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["procedureCode"] = e.ProcedureCode,
                    ["procedureReferenceId"] = e.ProcedureReferenceId?.ToString() ?? string.Empty,
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["reservedLineCount"] = e.ReservedLineCount.ToString(CultureInfo.InvariantCulture),
                    ["totalReservedQuantity"] = e.TotalReservedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class PatientItemConsumedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PatientItemConsumedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PatientItemConsumedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.PatientItemConsumed, "PatientConsumption", e.PatientConsumptionId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class PatientItemConsumptionReversedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PatientItemConsumptionReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PatientItemConsumptionReversedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.PatientItemConsumptionReversed, "PatientConsumption", e.PatientConsumptionId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class UnusedItemReturnedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<UnusedItemReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<UnusedItemReturnedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.UnusedItemReturned, "PatientConsumption", e.PatientConsumptionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["stockLotId"] = e.StockLotId?.ToString() ?? string.Empty,
                    ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["patientId"] = e.PatientId?.ToString() ?? string.Empty,
                    ["procedureId"] = e.ProcedureId?.ToString() ?? string.Empty,
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockReturnedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockReturnedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.StockReturned, "ReturnTransaction", e.ReturnTransactionId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockIssuedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockIssuedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockIssuedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payload = new Dictionary<string, string>
        {
            ["itemId"] = e.ItemId.ToString(),
            ["warehouseId"] = e.WarehouseId.ToString(),
            ["quantity"] = e.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        if (e.DestinationWarehouseId is { } dest)
            payload["destinationWarehouseId"] = dest.ToString();

        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.StockIssued, "InventoryTransaction", e.InventoryTransactionId, e.OccurredOn,
                payload, correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockTransferredToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockTransferredDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockTransferredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.StockTransferred, "WarehouseTransfer", e.WarehouseTransferId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["sourceWarehouseId"] = e.SourceWarehouseId.ToString(),
                    ["destinationWarehouseId"] = e.DestinationWarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockLowDetectedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockLowDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockLowDetectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(
                e.IsStockOut ? InventoryEventTypes.StockOutDetected : InventoryEventTypes.StockLowDetected,
                "Item", e.ItemId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["availableQuantity"] = e.AvailableQuantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["reorderPoint"] = e.ReorderPoint.ToString(System.Globalization.CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class CycleCountCompletedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<CycleCountCompletedDomainEvent>>
{
    public Task Handle(DomainEventNotification<CycleCountCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.CycleCountCompleted, "CycleCount", e.CycleCountId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(),
                    ["varianceLineCount"] = e.VarianceLineCount.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}


public sealed class StockDisposedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockDisposedDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockDisposedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.StockDisposed, "DisposalRequest", e.DisposalRequestId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}


public sealed class ProductRecallActivatedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ProductRecallActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallActivatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ProductRecallActivated, "ProductRecall", e.ProductRecallId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["source"] = e.Source,
                    ["classification"] = e.Classification,
                    ["reason"] = e.Reason,
                    ["activatedAt"] = e.ActivatedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ProductRecallClosedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ProductRecallClosedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallClosedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ProductRecallClosed, "ProductRecall", e.ProductRecallId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                    ["totalQuantityBlocked"] = e.TotalQuantityBlocked.ToString(CultureInfo.InvariantCulture),
                    ["closedAt"] = e.ClosedAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ProductRecallCancelledToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ProductRecallCancelledDomainEvent>>
{
    public Task Handle(DomainEventNotification<ProductRecallCancelledDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ProductRecallCancelled, "ProductRecall", e.ProductRecallId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["itemId"] = e.ItemId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}


public sealed class ConsignmentStockConsumedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ConsignmentStockConsumedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ConsignmentStockConsumedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ConsignmentStockConsumed, "ConsignmentConsumption", e.ConsignmentConsumptionId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}


public sealed class KanbanBinEmptiedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<KanbanBinEmptiedDomainEvent>>
{
    public Task Handle(DomainEventNotification<KanbanBinEmptiedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.KanbanBinEmptied, "KanbanBin", e.KanbanBinId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}


public sealed class TemperatureExcursionDetectedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<TemperatureExcursionDetectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TemperatureExcursionDetectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.TemperatureExcursionDetected, "TemperatureReading", e.TemperatureReadingId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["locationId"] = e.LocationId?.ToString() ?? string.Empty,
                    ["temperatureCelsius"] = e.TemperatureCelsius.ToString(CultureInfo.InvariantCulture),
                    ["minAllowedCelsius"] = e.MinAllowedCelsius?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    ["maxAllowedCelsius"] = e.MaxAllowedCelsius?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    ["readingAt"] = e.ReadingAt.ToString("O", CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class TemperatureExcursionReviewedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<TemperatureExcursionReviewedDomainEvent>>
{
    public Task Handle(DomainEventNotification<TemperatureExcursionReviewedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.TemperatureExcursionReviewed, "TemperatureExcursion", e.TemperatureExcursionId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}


public sealed class InventoryAdjustedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<InventoryAdjustedDomainEvent>>
{
    public Task Handle(DomainEventNotification<InventoryAdjustedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.InventoryAdjusted, "InventoryAdjustment", e.InventoryAdjustmentId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["lineCount"] = e.LineCount.ToString(CultureInfo.InvariantCulture),
                    ["totalValueImpact"] = e.TotalValueImpact.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ShipmentDelayedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ShipmentDelayedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ShipmentDelayedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ShipmentDelayed, "PurchaseOrder", e.PurchaseOrderId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["purchaseOrderLineId"] = e.PurchaseOrderLineId.ToString(),
                    ["requestedDate"] = e.RequestedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["confirmedDate"] = e.ConfirmedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["delayDays"] = e.DelayDays.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

// ---- Costing, contracts, planning and expiry (phases 1-4) ---------------------------------------

public sealed class InventoryCostPostedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<InventoryCostPostedDomainEvent>>
{
    public Task Handle(DomainEventNotification<InventoryCostPostedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        var payload = new Dictionary<string, string>
        {
            ["warehouseId"] = e.WarehouseId.ToString(),
            ["quantity"] = e.Quantity.ToString(CultureInfo.InvariantCulture),
            ["unitCost"] = e.UnitCost.ToString(CultureInfo.InvariantCulture),
            ["resultingAverageUnitCost"] = e.ResultingAverageUnitCost.ToString(CultureInfo.InvariantCulture),
            ["direction"] = e.Direction.ToString(),
            ["currencyCode"] = e.CurrencyCode,
        };

        if (e.TransactionType is { } transactionType)
            payload["transactionType"] = transactionType.ToString();

        if (!string.IsNullOrWhiteSpace(e.ReasonCode))
            payload["reasonCode"] = e.ReasonCode;

        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.InventoryCostPosted, "Item", e.ItemId, e.OccurredOn, payload,
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class SupplierContractActivatedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<SupplierContractActivatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<SupplierContractActivatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.SupplierContractActivated, "SupplierContract", e.ContractId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["contractNumber"] = e.ContractNumber,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["effectiveFrom"] = e.EffectiveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["effectiveTo"] = e.EffectiveTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class PurchaseOrderPriceVarianceToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PurchaseOrderPriceVarianceDetectedDomainEvent>>
{
    public Task Handle(
        DomainEventNotification<PurchaseOrderPriceVarianceDetectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(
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
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ReplenishmentSuggestedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ReplenishmentSuggestedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ReplenishmentSuggestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ReplenishmentSuggested, "ReplenishmentSuggestion", e.SuggestionId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["warehouseId"] = e.WarehouseId.ToString(),
                    ["action"] = e.Action,
                    ["suggestedQuantity"] = e.SuggestedQuantity.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockExpiringSoonToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockExpiringSoonDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockExpiringSoonDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ItemExpiringSoon, "StockLot", e.StockLotId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["lotNumber"] = e.LotNumber ?? string.Empty,
                    ["expiryDate"] = e.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["daysRemaining"] = e.DaysRemaining.ToString(CultureInfo.InvariantCulture),
                    ["quantityAtRisk"] = e.QuantityAtRisk.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class StockExpiredToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<StockExpiredDomainEvent>>
{
    public Task Handle(DomainEventNotification<StockExpiredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.ItemExpired, "StockLot", e.StockLotId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["itemId"] = e.ItemId.ToString(),
                    ["lotNumber"] = e.LotNumber ?? string.Empty,
                    ["expiryDate"] = e.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["quantityExpired"] = e.QuantityExpired.ToString(CultureInfo.InvariantCulture),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class AdvanceShippingNoticeAnnouncedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<AdvanceShippingNoticeAnnouncedDomainEvent>>
{
    public Task Handle(DomainEventNotification<AdvanceShippingNoticeAnnouncedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.AdvanceShippingNoticeAnnounced, "AdvanceShippingNotice", e.AdvanceShippingNoticeId, e.OccurredOn,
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
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class AdvanceShippingNoticeReceivedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<AdvanceShippingNoticeReceivedDomainEvent>>
{
    public Task Handle(DomainEventNotification<AdvanceShippingNoticeReceivedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            Envelope.Build(InventoryEventTypes.AdvanceShippingNoticeReceived, "AdvanceShippingNotice", e.AdvanceShippingNoticeId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["purchaseOrderId"] = e.PurchaseOrderId.ToString(),
                    ["goodsReceiptId"] = e.GoodsReceiptId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}
