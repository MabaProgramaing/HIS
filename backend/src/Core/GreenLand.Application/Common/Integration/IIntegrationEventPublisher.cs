namespace GreenLand.Application.Common.Integration;

/// <summary>
/// Port for publishing an integration event (spec §3.3 "adapter/port abstraction … domain code must
/// not depend on shared-platform implementation details"). The current implementation writes an
/// <c>OutboxMessage</c> row in the caller's transaction and re-dispatches in-process; a real async
/// transport can replace the implementation without any change to callers.
/// </summary>
public interface IIntegrationEventPublisher
{
    /// <summary>
    /// Stage <paramref name="integrationEvent"/> for delivery. MUST be called from inside a command's
    /// transaction so the outbox row commits atomically with the business change (spec §40.1).
    /// </summary>
    Task PublishAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken = default);
}
