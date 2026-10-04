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
        var now = dateTimeProvider.UtcNow;

        // Order by Id (time-ordered GUID v7) not OccurredAt — the SQLite test fixture cannot
        // ORDER BY a DateTimeOffset column, and Id preserves creation order anyway.
        //
        // The NextAttemptAt filter is applied SQL-side on purpose (HIS-155). Filtering in memory after
        // Take would let a handful of backing-off rows occupy the whole batch and starve rows that are
        // actually due — and DeadLettered rows would accumulate in every single query forever. This is
        // the shape WorkflowNotificationDelivery.IsDue already expresses.
        var due = await dbContext.OutboxMessages
            .Where(m => (m.Status == OutboxMessageStatus.Pending || m.Status == OutboxMessageStatus.Failed)
                        && (m.NextAttemptAt == null || m.NextAttemptAt <= now))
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

                message.MarkPublished(now);
                dispatched++;
            }
            catch (Exception exception)
            {
                message.MarkFailed(now, exception.Message);

                if (message.Status == OutboxMessageStatus.DeadLettered)
                {
                    // Logged apart from an ordinary retry, and at Critical, because it is not a retry:
                    // nothing will pick this up again. For a Pharmacy.Dispense* message that means an
                    // unbilled charge or -- worse -- a credit that never reached the patient's account.
                    logger.LogCritical(exception,
                        "Outbox message {EventId} ({EventType}) DEAD-LETTERED after {AttemptCount} attempts and will not be retried. "
                        + "This is a financial exception, not a queue entry.",
                        message.EventId, message.EventType, message.AttemptCount);
                }
                else
                {
                    logger.LogError(exception,
                        "Outbox message {EventId} ({EventType}) failed to publish; retry {AttemptCount} due at {NextAttemptAt}.",
                        message.EventId, message.EventType, message.AttemptCount, message.NextAttemptAt);
                }
            }
        }

        if (due.Count > 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        return dispatched;
    }

    private static IReadOnlyDictionary<string, string> DeserializePayload(string json) =>
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
}
