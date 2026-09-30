using System.Globalization;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events.Pharmacy;
using MediatR;

namespace GreenLand.Application.Features.Pharmacy.Integration;

/// <summary>
/// Stable versioned integration-event names for the Pharmacy module (spec §49.2). Billing, the shared
/// workflow/notification platform and analytics bind to these; the payload is a governed contract and
/// evolves through the version suffix.
/// </summary>
public static class PharmacyEventTypes
{
    public const string OrderVerified = "Pharmacy.Medication.Verified.v1";
    public const string ClarificationRequested = "Pharmacy.Medication.ClarificationRequested.v1";
    public const string ClarificationResolved = "Pharmacy.Medication.ClarificationResolved.v1";
    public const string DispenseFinalized = "Pharmacy.Dispense.Finalized.v1";
    public const string DispenseLineCharged = "Pharmacy.DispenseLine.Charged.v1";
    public const string DispenseDelivered = "Pharmacy.Dispense.Delivered.v1";
    public const string DispenseReversed = "Pharmacy.Dispense.Reversed.v1";
    public const string DispenseLineChargeReversed = "Pharmacy.DispenseLine.ChargeReversed.v1";
    public const string MedicationReturned = "Pharmacy.Medication.Returned.v1";
    public const string MedicationWasted = "Pharmacy.Medication.Wasted.v1";

    /// <summary>Whether pharmacy has the take-home supply ready (spec §30; HIS-095).</summary>
    public const string DischargeMedicationStatus = "Pharmacy.DischargeMedicationStatus.v1";

    // Alertable events (HIS-057): routed to people through the shared alert rules, not to systems.
    public const string RecallFollowUpCreated = "Pharmacy.Recall.FollowUpCreated.v1";
    public const string RestrictedAntimicrobialRequested = "Pharmacy.Order.RestrictedAntimicrobialRequested.v1";
    public const string ShortageDeclared = "Pharmacy.Shortage.Declared.v1";
    public const string ControlledDrugDiscrepancyOpened = "Pharmacy.ControlledDrug.DiscrepancyOpened.v1";

    /// <summary>A new order's first dose passed its SLA without reaching the patient (spec §12; HIS-120).</summary>
    public const string FirstDoseOverdue = "Pharmacy.Order.FirstDoseOverdue.v1";

    public const int SchemaVersion = 1;
}

/// <summary>
/// Bridges pharmacy domain events onto the integration boundary through the transactional outbox
/// (spec §49.3): the outbox row commits in the same transaction as the business change, so a charge
/// can never be lost because Billing was down (§24 "committed dispense remains valid and the charge
/// event is retained in Outbox for retry"). Since HIS-059 that is literally one SaveChanges: the
/// shared <c>OutboxSavingChangesInterceptor</c> stages the row with the aggregate, and the
/// <c>*ToOutboxHandler</c>s below only deliver in-process and mark it.
///
/// Payloads carry identifiers and quantities only -- no clinical narrative, no patient chart, no
/// pharmacist notes (spec §49.3). The shapes live in <see cref="PharmacyIntegrationEnvelopes"/>.
/// </summary>
internal static class PharmacyEnvelope
{
    internal static IntegrationEvent Build(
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
            SchemaVersion: PharmacyEventTypes.SchemaVersion,
            OccurredAt: occurredAt,
            AggregateType: aggregateType,
            AggregateId: aggregateId,
            CorrelationId: correlation.CorrelationId,
            Payload: payload,
            FacilityId: facilityId,
            CausationId: correlation.CausationId,
            ActorId: currentUser.UserId);

    internal static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}

// The post-commit path for each Pharmacy domain event: one handler per event, each handing the
// event to IDomainEventOutboxPublisher, which delivers the row the interceptor staged -- or, for an
// event raised outside a tracked aggregate, builds the envelope from the same table and stages it
// the old way.

public sealed class PharmacyOrderVerifiedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<PharmacyOrderVerifiedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PharmacyOrderVerifiedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ClarificationRequestedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ClarificationRequestedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ClarificationRequestedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class ClarificationResolvedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<ClarificationResolvedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ClarificationResolvedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class DispenseFinalizedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<DispenseFinalizedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseFinalizedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class DispenseLineChargedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<DispenseLineChargedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseLineChargedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class DispenseDeliveredToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<DispenseDeliveredDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseDeliveredDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

/// <summary>
/// Publishes the take-home supply's readiness (spec §30; HIS-095) so discharge planning reads the
/// claim rather than ringing the pharmacy to ask.
/// </summary>
public sealed class DischargeMedicationStatusToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<DischargeMedicationStatusChangedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DischargeMedicationStatusChangedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class MedicationReturnedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<MedicationReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<MedicationReturnedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class MedicationWastedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<MedicationWastedDomainEvent>>
{
    public Task Handle(DomainEventNotification<MedicationWastedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class DispenseReversedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<DispenseReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseReversedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}

public sealed class DispenseLineChargeReversedToOutboxHandler(IDomainEventOutboxPublisher publisher)
    : INotificationHandler<DomainEventNotification<DispenseLineChargeReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseLineChargeReversedDomainEvent> notification, CancellationToken cancellationToken) =>
        publisher.PublishAsync(notification.DomainEvent, cancellationToken);
}
