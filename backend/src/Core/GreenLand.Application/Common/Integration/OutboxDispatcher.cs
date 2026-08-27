using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Common.Integration;

/// <summary>
/// Drains <see cref="OutboxMessage"/> rows that are still <see cref="OutboxMessageStatus.Pending"/>
/// or <see cref="OutboxMessageStatus.Failed"/> and re-publishes them in-process, marking each
/// Published on success or Failed (retriable, attempt count incremented) on error (spec §40.1).
///
/// Today this is a safety net: <c>InProcessIntegrationEventPublisher</c> already publishes
/// synchronously, so rows are normally Published before the dispatcher ever sees them. It exists so
/// the drain-and-retry path is real and tested (spec Appendix B "Outbox/inbox … covered by
/// automated tests"), and so swapping in a real async transport is a one-class change.
/// </summary>
public sealed class OutboxDispatcher(
    IApplicationDbContext dbContext,
    IPublisher mediator,
    IDateTimeProvider dateTimeProvider,
    ILogger<OutboxDispatcher> logger)
{
    private const int BatchSize = 100;

    public async Task<int> DispatchPendingAsync(CancellationToken cancellationToken = default)
    {
        // Order by Id (time-ordered GUID v7) not OccurredAt — the SQLite test fixture cannot
        // ORDER BY a DateTimeOffset column, and Id preserves creation order anyway.
        var due = await dbContext.OutboxMessages
            .Where(m => m.Status == OutboxMessageStatus.Pending || m.Status == OutboxMessageStatus.Failed)
            .OrderBy(m => m.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var dispatched = 0;

        foreach (var message in due)
        {
            try
            {
                await mediator.Publish(
                    new IntegrationEventNotification(new IntegrationEvent(
                        message.EventId, message.EventType, message.SchemaVersion, message.OccurredAt,
                        message.AggregateType, message.AggregateId, message.CorrelationId,
                        DeserializePayload(message.Payload), message.FacilityId, message.CausationId, message.ActorId)),
                    cancellationToken);

                message.MarkPublished(dateTimeProvider.UtcNow);
                dispatched++;
            }
            catch (Exception exception)
            {
                message.MarkFailed(dateTimeProvider.UtcNow, exception.Message);
                logger.LogError(exception, "Outbox message {EventId} ({EventType}) failed to publish; will retry.",
                    message.EventId, message.EventType);
            }
        }

        if (due.Count > 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        return dispatched;
    }

    private static IReadOnlyDictionary<string, string> DeserializePayload(string json) =>
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
}
