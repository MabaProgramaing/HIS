namespace GreenLand.Application.Common.Integration;

/// <summary>
/// The event envelope every Inventory integration event carries (spec §4.1). Consumers dedupe on
/// <see cref="EventId"/>, evolve safely on <see cref="SchemaVersion"/>, and correlate across the
/// end-to-end business process on <see cref="CorrelationId"/>. The <see cref="Payload"/> holds only
/// minimal business facts — no unrelated clinical or sensitive information (spec §4.1, §41).
/// </summary>
public sealed record IntegrationEvent(
    Guid EventId,
    string EventType,
    int SchemaVersion,
    DateTimeOffset OccurredAt,
    string AggregateType,
    Guid AggregateId,
    Guid CorrelationId,
    IReadOnlyDictionary<string, string> Payload,
    Guid? FacilityId = null,
    Guid? CausationId = null,
    Guid? ActorId = null);
