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

    // Alertable events (HIS-057): routed to people through the shared alert rules, not to systems.
    public const string RecallFollowUpCreated = "Pharmacy.Recall.FollowUpCreated.v1";
    public const string RestrictedAntimicrobialRequested = "Pharmacy.Order.RestrictedAntimicrobialRequested.v1";
    public const string ShortageDeclared = "Pharmacy.Shortage.Declared.v1";
    public const string ControlledDrugDiscrepancyOpened = "Pharmacy.ControlledDrug.DiscrepancyOpened.v1";

    public const int SchemaVersion = 1;
}

/// <summary>
/// Bridges pharmacy domain events onto the integration boundary through the transactional outbox
/// (spec §49.3): the outbox row commits in the same transaction as the business change, so a charge
/// can never be lost because Billing was down (§24 "committed dispense remains valid and the charge
/// event is retained in Outbox for retry").
///
/// Payloads carry identifiers and quantities only -- no clinical narrative, no patient chart, no
/// pharmacist notes (spec §49.3).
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

public sealed class PharmacyOrderVerifiedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PharmacyOrderVerifiedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PharmacyOrderVerifiedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.OrderVerified, "PharmacyVerification", e.PharmacyVerificationId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                    ["patientId"] = e.PatientId.ToString(),
                    ["orderVersion"] = e.OrderVersion.ToString(CultureInfo.InvariantCulture),
                    ["outcome"] = e.Outcome,
                    ["clearsForDispensing"] = e.ClearsForDispensing.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ClarificationRequestedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ClarificationRequestedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ClarificationRequestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.ClarificationRequested, "PrescriberClarification", e.ClarificationId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                    ["patientId"] = e.PatientId.ToString(),
                    // The prescriber to route the task to; the shared platform owns the routing itself.
                    ["prescriberUserId"] = e.PrescriberUserId?.ToString() ?? string.Empty,
                    ["issueType"] = e.IssueType,
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class ClarificationResolvedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ClarificationResolvedDomainEvent>>
{
    public Task Handle(DomainEventNotification<ClarificationResolvedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.ClarificationResolved, "PrescriberClarification", e.ClarificationId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                    ["patientId"] = e.PatientId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class DispenseFinalizedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<DispenseFinalizedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseFinalizedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.DispenseFinalized, "Dispense", e.DispenseId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                    ["patientId"] = e.PatientId.ToString(),
                    ["encounterId"] = e.EncounterId.ToString(),
                    ["pharmacyLocationId"] = e.PharmacyLocationId.ToString(),
                    ["isComplete"] = e.IsComplete.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

/// <summary>
/// The charge event Billing consumes (spec §41). One per dispensed line, keyed by the line id, so
/// Billing can prevent duplicate charging on source-transaction identity rather than guesswork.
/// </summary>
public sealed class DispenseLineChargedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<DispenseLineChargedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseLineChargedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.DispenseLineCharged, "DispenseLine", e.DispenseLineId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["dispenseId"] = e.DispenseId.ToString(),
                    ["patientId"] = e.PatientId.ToString(),
                    ["encounterId"] = e.EncounterId.ToString(),
                    ["medicationConceptId"] = e.MedicationConceptId.ToString(),
                    ["medicationCode"] = e.MedicationCode,
                    ["medicationProductId"] = e.MedicationProductId.ToString(),
                    ["inventoryItemId"] = e.InventoryItemId.ToString(),
                    ["quantity"] = PharmacyEnvelope.Number(e.Quantity),
                    ["inventoryTransactionId"] = e.InventoryTransactionId?.ToString() ?? string.Empty,
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class DispenseDeliveredToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<DispenseDeliveredDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseDeliveredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.DispenseDelivered, "Dispense", e.DispenseId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                    ["patientId"] = e.PatientId.ToString(),
                    ["receivedByUserId"] = e.ReceivedByUserId.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

/// <summary>
/// The credit event Billing consumes (spec §28, §41). References the original dispense line, so a
/// credit matches the charge it reverses -- Pharmacy never edits an invoice.
/// </summary>
public sealed class MedicationReturnedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<MedicationReturnedDomainEvent>>
{
    public Task Handle(DomainEventNotification<MedicationReturnedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.MedicationReturned, "PharmacyReturn", e.PharmacyReturnId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["dispenseId"] = e.DispenseId.ToString(),
                    ["dispenseLineId"] = e.DispenseLineId.ToString(),
                    ["patientId"] = e.PatientId.ToString(),
                    ["encounterId"] = e.EncounterId.ToString(),
                    ["medicationConceptId"] = e.MedicationConceptId.ToString(),
                    ["quantity"] = PharmacyEnvelope.Number(e.Quantity),
                    ["restocked"] = e.Restocked.ToString(),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class MedicationWastedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<MedicationWastedDomainEvent>>
{
    public Task Handle(DomainEventNotification<MedicationWastedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.MedicationWasted, "PharmacyReturn", e.PharmacyReturnId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["dispenseLineId"] = e.DispenseLineId.ToString(),
                    ["medicationConceptId"] = e.MedicationConceptId.ToString(),
                    ["quantity"] = PharmacyEnvelope.Number(e.Quantity),
                    ["isControlled"] = e.IsControlled.ToString(),
                    ["witnessUserId"] = e.WitnessUserId?.ToString() ?? string.Empty,
                },
                correlation, currentUser),
            cancellationToken);
    }
}

/// <summary>
/// The correction reversal (spec §28, HIS-056). Header-level, like the finalization it undoes;
/// the witness rides along because the controlled-drug register entry names the same person.
/// </summary>
public sealed class DispenseReversedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<DispenseReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseReversedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payload = new Dictionary<string, string>
        {
            ["number"] = e.Number,
            ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
            ["patientId"] = e.PatientId.ToString(),
            ["encounterId"] = e.EncounterId.ToString(),
            ["pharmacyLocationId"] = e.PharmacyLocationId.ToString(),
            ["reversedByUserId"] = e.ReversedByUserId.ToString(),
            ["reason"] = e.Reason,
        };

        if (e.WitnessUserId is { } witness)
            payload["witnessUserId"] = witness.ToString();

        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.DispenseReversed, "Dispense", e.DispenseId, e.OccurredOn, payload, correlation, currentUser),
            cancellationToken);
    }
}

/// <summary>
/// The credit Billing consumes (spec §41, HIS-056): one per reversed line, aggregate id = the line
/// id, exactly as the charge was keyed, so Billing credits by identity rather than by matching.
/// </summary>
public sealed class DispenseLineChargeReversedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<DispenseLineChargeReversedDomainEvent>>
{
    public Task Handle(DomainEventNotification<DispenseLineChargeReversedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payload = new Dictionary<string, string>
        {
            ["dispenseId"] = e.DispenseId.ToString(),
            ["dispenseLineId"] = e.DispenseLineId.ToString(),
            ["patientId"] = e.PatientId.ToString(),
            ["encounterId"] = e.EncounterId.ToString(),
            ["medicationConceptId"] = e.MedicationConceptId.ToString(),
            ["medicationProductId"] = e.MedicationProductId.ToString(),
            ["inventoryItemId"] = e.InventoryItemId.ToString(),
            ["quantity"] = PharmacyEnvelope.Number(e.Quantity),
        };

        if (e.ReversalInventoryTransactionId is { } reversal)
            payload["reversalInventoryTransactionId"] = reversal.ToString();

        return publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.DispenseLineChargeReversed, "DispenseLine", e.DispenseLineId, e.OccurredOn, payload, correlation, currentUser),
            cancellationToken);
    }
}
