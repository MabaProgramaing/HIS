using GreenLand.Application.Common.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Persistence.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Integration;

/// <summary>
/// Spec §40.1/§40.2 + Appendix B: the transactional outbox writes atomically with the business
/// change and stays retriable on a failed publish; the inbox makes a replayed inbound message a
/// no-op.
/// </summary>
public class OutboxAndInboxTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private InProcessIntegrationEventPublisher CreatePublisher(IPublisher mediator) =>
        new(_fixture.DbContext, mediator, _clock);

    private static IntegrationEvent SampleEvent() =>
        new(
            EventId: Guid.CreateVersion7(),
            EventType: "Inventory.PurchaseOrder.Submitted.v1",
            SchemaVersion: 1,
            OccurredAt: DateTimeOffset.UtcNow,
            AggregateType: "PurchaseOrder",
            AggregateId: Guid.CreateVersion7(),
            CorrelationId: Guid.CreateVersion7(),
            Payload: new Dictionary<string, string> { ["number"] = "PO-1" });

    [Fact]
    public async Task PublishAsync_WritesAnOutboxRowInTheCurrentContext()
    {
        var evt = SampleEvent();

        await CreatePublisher(new NoOpPublisher()).PublishAsync(evt);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var row = await _fixture.DbContext.OutboxMessages.SingleAsync();
        Assert.Equal(evt.EventId, row.EventId);
        Assert.Equal(evt.EventType, row.EventType);
        Assert.Equal(evt.CorrelationId, row.CorrelationId);
        Assert.Equal(OutboxMessageStatus.Published, row.Status);
        Assert.Contains("PO-1", row.Payload);
    }

    [Fact]
    public async Task OutboxDispatcher_RepublishesAFailedRowUntilItSucceeds()
    {
        // Stage a row that a first in-process publish left Failed (the transport threw).
        var evt = SampleEvent();
        var failed = OutboxMessage.Create(
            evt.EventId, evt.EventType, evt.SchemaVersion, evt.AggregateType, evt.AggregateId,
            evt.CorrelationId, "{\"number\":\"PO-1\"}", evt.OccurredAt);
        failed.MarkFailed(_clock.UtcNow, "boom");
        _fixture.DbContext.OutboxMessages.Add(failed);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var dispatcher = new OutboxDispatcher(_fixture.DbContext, new NoOpPublisher(), _clock,
            NullLogger<OutboxDispatcher>.Instance);

        var dispatched = await dispatcher.DispatchPendingAsync();

        Assert.Equal(1, dispatched);
        var row = await _fixture.DbContext.OutboxMessages.SingleAsync();
        Assert.Equal(OutboxMessageStatus.Published, row.Status);
        Assert.Equal(2, row.AttemptCount); // one failed attempt + this one
    }

    [Fact]
    public async Task OutboxDispatcher_MarksARowFailedWhenTheSubscriberThrows()
    {
        var evt = SampleEvent();
        var pending = OutboxMessage.Create(
            evt.EventId, evt.EventType, evt.SchemaVersion, evt.AggregateType, evt.AggregateId,
            evt.CorrelationId, "{}", evt.OccurredAt);
        _fixture.DbContext.OutboxMessages.Add(pending);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var dispatcher = new OutboxDispatcher(_fixture.DbContext, new ThrowingPublisher(), _clock,
            NullLogger<OutboxDispatcher>.Instance);

        var dispatched = await dispatcher.DispatchPendingAsync();

        Assert.Equal(0, dispatched);
        var row = await _fixture.DbContext.OutboxMessages.SingleAsync();
        Assert.Equal(OutboxMessageStatus.Failed, row.Status);
        Assert.Equal("Simulated transport failure.", row.Error);
    }

    [Fact]
    public async Task InboxGuard_ReportsAReplayedMessageAsAlreadyProcessed()
    {
        var guard = new InboxGuard(_fixture.DbContext, _clock);

        Assert.False(await guard.AlreadyProcessedAsync("MSG-1", "workflow"));

        await guard.MarkProcessedAsync("MSG-1", "workflow", "ApprovalOutcome");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(await guard.AlreadyProcessedAsync("MSG-1", "workflow"));
        Assert.False(await guard.AlreadyProcessedAsync("MSG-1", "pharmacy")); // scoped by source
    }

    public void Dispose() => _fixture.Dispose();

    private sealed class ThrowingPublisher : IPublisher
    {
        public Task Publish(object notification, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated transport failure.");

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification => throw new InvalidOperationException("Simulated transport failure.");
    }
}
