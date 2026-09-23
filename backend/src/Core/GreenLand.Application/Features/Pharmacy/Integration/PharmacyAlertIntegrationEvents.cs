using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Domain.Events.Pharmacy;
using MediatR;

namespace GreenLand.Application.Features.Pharmacy.Integration;

// ---- Alertable events (spec §23, §39, HIS-057) ---------------------------------------------------
//
// The post-commit path for the four events the shared alert rules route to people. Their envelopes
// carry the facility resolved from the pharmacy location's warehouse; since HIS-059 the row is
// staged in the aggregate's own save (without the facility) and the publisher resolves it after the
// commit -- see PharmacyIntegrationEnvelopes. These handlers only hand the event on.

public sealed class RecallFollowUpCreatedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<RecallFollowUpCreatedDomainEvent>>
{
    public Task Handle(DomainEventNotification<RecallFollowUpCreatedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class RestrictedAntimicrobialRequestedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<RestrictedAntimicrobialRequestedDomainEvent>>
{
    public Task Handle(DomainEventNotification<RestrictedAntimicrobialRequestedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class MedicationShortageDeclaredToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<MedicationShortageDeclaredDomainEvent>>
{
    public Task Handle(DomainEventNotification<MedicationShortageDeclaredDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class FirstDoseOverdueToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<FirstDoseOverdueDomainEvent>>
{
    public Task Handle(DomainEventNotification<FirstDoseOverdueDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ControlledDrugDiscrepancyOpenedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ControlledDrugDiscrepancyOpenedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ControlledDrugDiscrepancyOpenedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}
