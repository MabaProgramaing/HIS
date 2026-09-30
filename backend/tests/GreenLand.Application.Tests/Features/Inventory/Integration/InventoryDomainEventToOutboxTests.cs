using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Integration;

/// <summary>
/// Each Inventory domain event is bridged onto a stable, versioned integration event carrying the
/// correlation id and a minimal payload (spec §4.1, §36). Through the handler and the fallback path
/// of <see cref="DomainEventOutboxPublisher"/> (nothing staged), so the envelope lands on
/// <see cref="IIntegrationEventPublisher"/> as it did before HIS-049.
/// </summary>
public class InventoryDomainEventToOutboxTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly RecordingIntegrationEventPublisher _publisher = new();
    private readonly FakeCorrelationContext _correlation = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.CreateVersion7() };

    private DomainEventOutboxPublisher Publisher() =>
        new(_publisher, new OutboxStaging(), [new InventoryEnvelopeSource()], new NoOpPublisher(), _fixture.DbContext, new FakeDateTimeProvider(), _correlation, _currentUser);

    [Fact]
    public async Task PurchaseOrderSubmitted_ProducesAVersionedEnvelope()
    {
        var poId = Guid.CreateVersion7();
        var handler = new PurchaseOrderSubmittedToOutboxHandler(Publisher());

        await handler.Handle(
            new DomainEventNotification<PurchaseOrderSubmittedDomainEvent>(
                new PurchaseOrderSubmittedDomainEvent(poId, "PO-42", Guid.CreateVersion7(), Guid.CreateVersion7())),
            CancellationToken.None);

        var evt = Assert.Single(_publisher.Published);
        Assert.Equal(InventoryEventTypes.PurchaseOrderSubmitted, evt.EventType);
        Assert.Equal(1, evt.SchemaVersion);
        Assert.Equal("PurchaseOrder", evt.AggregateType);
        Assert.Equal(poId, evt.AggregateId);
        Assert.Equal(_correlation.CorrelationId, evt.CorrelationId);
        Assert.Equal(_currentUser.UserId, evt.ActorId);
        Assert.Equal("PO-42", evt.Payload["number"]);
        Assert.NotEqual(Guid.Empty, evt.EventId);
    }

    [Fact]
    public async Task StockLowDetected_UsesTheStockOutEventTypeWhenAvailableIsZero()
    {
        var itemId = Guid.CreateVersion7();
        var handler = new StockLowDetectedToOutboxHandler(Publisher());

        await handler.Handle(
            new DomainEventNotification<StockLowDetectedDomainEvent>(
                new StockLowDetectedDomainEvent(itemId, Guid.CreateVersion7(), 0m, 100m)),
            CancellationToken.None);

        Assert.Equal(InventoryEventTypes.StockOutDetected, _publisher.Published[0].EventType);
    }

    [Fact]
    public async Task StockLowDetected_UsesTheLowEventTypeWhenSomeStockRemains()
    {
        var handler = new StockLowDetectedToOutboxHandler(Publisher());

        await handler.Handle(
            new DomainEventNotification<StockLowDetectedDomainEvent>(
                new StockLowDetectedDomainEvent(Guid.CreateVersion7(), Guid.CreateVersion7(), 20m, 100m)),
            CancellationToken.None);

        Assert.Equal(InventoryEventTypes.StockLowDetected, _publisher.Published[0].EventType);
    }

    public void Dispose() => _fixture.Dispose();
}
