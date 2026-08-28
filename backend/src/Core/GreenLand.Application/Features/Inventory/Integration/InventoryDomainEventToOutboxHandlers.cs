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
