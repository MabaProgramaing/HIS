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

    // The two OutboxDispatcher tests that used to live here moved to OutboxDeadLetteringTests (HIS-155),
    // with their intent unchanged. The dispatcher now filters NextAttemptAt SQL-side so a backing-off row
    // is not re-polled, and the SQLite provider cannot translate a DateTimeOffset comparison -- it throws.
    // HIS-147 established that bending the production query to suit this provider is what produced two
    // user-facing defects, so the query stayed correct and the tests moved to PostgreSQL.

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
}
