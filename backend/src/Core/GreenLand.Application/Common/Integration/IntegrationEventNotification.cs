using MediatR;

namespace GreenLand.Application.Common.Integration;

/// <summary>
/// MediatR wrapper for an <see cref="IntegrationEvent"/> so in-process subscribers (test adapters,
/// or later a real transport bridge) can react to it. Published by
/// <c>IIntegrationEventPublisher.PublishAsync</c>.
/// </summary>
public sealed record IntegrationEventNotification(IntegrationEvent Event) : INotification;
