using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Orders;

/// <summary>
/// Brings clinical medication orders into the pharmacy queue (spec §15).
///
/// The medication is resolved structurally, through the EMR catalog entry's link to a pharmacy
/// concept -- never by matching the medication name. An order whose catalog entry has no linked
/// concept still enters the queue, but unresolved: a pharmacist maps it explicitly, because a guessed
/// medication is a dispensing error waiting to happen.
///
/// Intake is idempotent on <see cref="PharmacyOrder.MedicationOrderId"/>, so a replayed event updates
/// the existing queue entry instead of creating a second one (spec §15, §53.5).
/// </summary>
internal static class PharmacyOrderIntake
{
    internal static async Task SyncAsync(
        IApplicationDbContext dbContext,
        Guid medicationOrderId,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken,
        IPharmacyReservationService? reservations = null)
    {
        var order = await dbContext.MedicationOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == medicationOrderId, cancellationToken);

        if (order is null)
            return;

        var concept = order.MedicationDefinitionId is { } definitionId
            ? await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.MedicationDefinitionId == definitionId && c.IsActive)
                .Select(c => new { c.Id, c.AntimicrobialLevel })
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        var conceptId = concept?.Id;

        var display = BuildDisplay(order);

        var existing = await dbContext.PharmacyOrders
            .FirstOrDefaultAsync(p => p.MedicationOrderId == medicationOrderId, cancellationToken);

        if (existing is null)
        {
            var created = PharmacyOrder.Create(
                order.Id,
                order.PatientId,
                order.EncounterId,
                display,
                order.Route,
                order.StartDate,
                receivedAt,
                conceptId,
                order.Dose,
                order.DoseValue,
                order.DoseUnitItemId,
                order.Frequency,
                order.EndDate,
                instructions: order.Instructions);

            // Stewardship hears about a restricted antimicrobial the moment it enters the queue (spec §23).
            if (concept is not null)
                created.RaiseRestrictedAntimicrobialRequested(concept.AntimicrobialLevel);

            dbContext.PharmacyOrders.Add(created);

            return;
        }

        // A discontinued or cancelled clinical order must stop future dispensing while leaving what
        // has already been dispensed intact (spec §15).
        if (order.Status is MedicationOrderStatus.Discontinued or MedicationOrderStatus.Cancelled)
        {
            existing.Cancel(receivedAt);

            // Stock held for an order nobody will dispense goes back to the shelf (spec §8.1; HIS-074).
            if (reservations is not null)
                await reservations.ReleaseForOrderAsync(existing, expired: false, cancellationToken);

            return;
        }

        if (existing.IsClosed)
            return;

        if (!HasClinicallySignificantChange(existing, order, display, conceptId))
            return;

        existing.ApplyAmendment(
            receivedAt,
            display,
            order.Route,
            order.StartDate,
            conceptId,
            order.Dose,
            order.DoseValue,
            order.DoseUnitItemId,
            order.Frequency,
            order.EndDate,
            existing.Priority,
            order.Instructions);
    }

    /// <summary>
    /// Only a change to what is actually given re-opens the queue entry. Without this, any unrelated
    /// touch of the clinical order would bump the version and discard a valid verification.
    /// </summary>
    private static bool HasClinicallySignificantChange(
        PharmacyOrder existing, MedicationOrder order, string display, Guid? conceptId) =>
        existing.MedicationConceptId != conceptId
        || !string.Equals(existing.MedicationDisplay, display, StringComparison.Ordinal)
        || existing.Route != order.Route
        || existing.DoseValue != order.DoseValue
        || existing.DoseUnitItemId != order.DoseUnitItemId
        || !string.Equals(existing.DoseDisplay, order.Dose, StringComparison.Ordinal)
        || !string.Equals(existing.FrequencyDisplay, order.Frequency, StringComparison.Ordinal)
        || existing.StartDate != order.StartDate
        || existing.EndDate != order.EndDate;

    private static string BuildDisplay(MedicationOrder order) =>
        string.IsNullOrWhiteSpace(order.Strength)
            ? order.MedicationName
            : $"{order.MedicationName} {order.Strength}";
}

/// <summary>Queues a newly prescribed medication for pharmacist review.</summary>
public sealed class MedicationOrderPrescribedPharmacyIntakeHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock)
    : INotificationHandler<DomainEventNotification<MedicationOrderPrescribedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<MedicationOrderPrescribedDomainEvent> notification, CancellationToken cancellationToken)
    {
        await PharmacyOrderIntake.SyncAsync(
            dbContext, notification.DomainEvent.MedicationOrderId, clock.UtcNow, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Keeps the queue in step when the clinical order is held, resumed, discontinued or cancelled
/// (spec §15). Amendments to dose/route/frequency reach pharmacy through the same path.
/// </summary>
public sealed class MedicationOrderStatusChangedPharmacyIntakeHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IPharmacyReservationService reservations)
    : INotificationHandler<DomainEventNotification<MedicationOrderStatusChangedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<MedicationOrderStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        await PharmacyOrderIntake.SyncAsync(
            dbContext, notification.DomainEvent.MedicationOrderId, clock.UtcNow, cancellationToken, reservations);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
