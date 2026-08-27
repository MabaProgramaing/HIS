using GreenLand.Application.Common.Integration;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// Test double for <see cref="IIntegrationEventPublisher"/>: records every event it was asked to
/// publish (for assertions) and optionally throws to exercise the outbox retry path.
/// </summary>
public sealed class RecordingIntegrationEventPublisher : IIntegrationEventPublisher
{
    public List<IntegrationEvent> Published { get; } = [];

    public bool ThrowOnPublish { get; set; }

    public Task PublishAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (ThrowOnPublish)
            throw new InvalidOperationException("Simulated transport failure.");

        Published.Add(integrationEvent);
        return Task.CompletedTask;
    }
}
