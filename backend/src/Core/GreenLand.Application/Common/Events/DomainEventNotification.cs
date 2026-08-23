using GreenLand.Domain.Common;
using MediatR;

namespace GreenLand.Application.Common.Events;

/// <summary>
/// Wraps a plain-CLR domain event as a MediatR notification. Domain stays free of the MediatR
/// dependency; this adapter lives in Application where MediatR is already a first-class citizen.
/// </summary>
public sealed class DomainEventNotification<TDomainEvent>(TDomainEvent domainEvent) : INotification
    where TDomainEvent : IDomainEvent
{
    public TDomainEvent DomainEvent { get; } = domainEvent;
}
