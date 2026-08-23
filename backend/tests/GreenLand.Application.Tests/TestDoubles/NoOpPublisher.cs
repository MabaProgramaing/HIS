using MediatR;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Domain event dispatch is out of scope for these ledger tests -- they only exercise SaveChanges.</summary>
public sealed class NoOpPublisher : IPublisher
{
    public Task Publish(object notification, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification => Task.CompletedTask;
}
