using System.Text.Json;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using MediatR;

namespace GreenLand.Persistence.Integration;

/// <summary>
/// The current <see cref="IIntegrationEventPublisher"/>: writes an <see cref="OutboxMessage"/> row
/// into the caller's open transaction (so it commits atomically with the business change — spec
/// §40.1) AND immediately re-publishes the event in-process via MediatR, matching how the rest of
/// this codebase dispatches events today. When a real async transport lands, this class is replaced
/// and the OutboxDispatcher (which already drains Pending rows) becomes the delivery path — no
/// caller changes.
/// </summary>
public sealed class InProcessIntegrationEventPublisher(
    IApplicationDbContext dbContext,
    IPublisher mediator,
    IDateTimeProvider dateTimeProvider)
    : IIntegrationEventPublisher
{
    public async Task PublishAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var payloadJson = JsonSerializer.Serialize(integrationEvent.Payload);

        var outboxMessage = OutboxMessage.Create(
            integrationEvent.EventId,
            integrationEvent.EventType,
            integrationEvent.SchemaVersion,
            integrationEvent.AggregateType,
            integrationEvent.AggregateId,
            integrationEvent.CorrelationId,
            payloadJson,
            integrationEvent.OccurredAt,
            integrationEvent.FacilityId,
            integrationEvent.CausationId,
            integrationEvent.ActorId);

        dbContext.OutboxMessages.Add(outboxMessage);

        // In-process delivery today. A subscriber that fails here would roll the transaction back
        // with the business change — acceptable while delivery is synchronous; the async publisher
        // that replaces this class will decouple the two (spec §44 Availability).
        await mediator.Publish(new IntegrationEventNotification(integrationEvent), cancellationToken);

        outboxMessage.MarkPublished(dateTimeProvider.UtcNow);
    }
}
