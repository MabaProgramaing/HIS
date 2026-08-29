using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Features.Hr.Integration.EventHandlers;

/// <summary>
/// Builds the versioned <see cref="IntegrationEvent"/> envelope for each of the 7 HR domain events
/// (spec §136-137), mirroring <c>Features.Inventory.Integration.Envelope</c> exactly so HR events go
/// through the same real transactional outbox (<see cref="IIntegrationEventPublisher"/> stages an
/// <c>OutboxMessage</c> row in the caller's transaction and dispatches in-process; <c>OutboxDispatcher</c>
/// retries anything left Pending/Failed) instead of the old HR-only, always-"Delivered",
/// never-retried <c>IntegrationMessageLog</c> table this replaces.
/// </summary>
internal static class HrIntegrationEnvelope
{
    public static IntegrationEvent Build(
        string eventType,
        string aggregateType,
        Guid aggregateId,
        DateTimeOffset occurredAt,
        IReadOnlyDictionary<string, string> payload,
        ICorrelationContext correlation,
        ICurrentUserService currentUser,
        Guid? facilityId = null) =>
        new(
            EventId: Guid.CreateVersion7(),
            EventType: eventType,
            SchemaVersion: IntegrationEventTypes.SchemaVersion,
            OccurredAt: occurredAt,
            AggregateType: aggregateType,
            AggregateId: aggregateId,
            CorrelationId: correlation.CorrelationId,
            Payload: payload,
            FacilityId: facilityId,
            CausationId: correlation.CausationId,
            ActorId: currentUser.UserId);
}
