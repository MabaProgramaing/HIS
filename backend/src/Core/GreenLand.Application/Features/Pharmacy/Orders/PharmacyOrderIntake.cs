using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Pharmacy.Routing;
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
/// Two things make intake safe to re-run (spec §15, §53.5; HIS-082):
/// <list type="bullet">
/// <item>the inbox (<see cref="IInboxGuard"/>, source <c>emr</c>) rejects a message this pharmacy has
/// already applied, so a re-delivered order event is a no-op rather than a second version; and</item>
/// <item>the queue entry is looked up by <see cref="PharmacyOrder.MedicationOrderId"/> among the
/// <see cref="PharmacyOrder.IsCurrentVersion"/> rows, so at most one live entry exists per clinical
/// order however many versions it has been through.</item>
/// </list>
/// </summary>
internal static class PharmacyOrderIntake
{
    /// <summary>The inbox source for everything arriving from the clinical record (spec §40.2).</summary>
    internal const string InboxSource = "emr";

    internal const string InboxMessageType = "MedicationOrderEvent";

    internal static async Task SyncAsync(
        IApplicationDbContext dbContext,
        IInboxGuard inbox,
        Guid medicationOrderId,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken,
        IPharmacyReservationService? reservations = null,
        IPharmacyRoutingService? routing = null)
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

        var messageId = MessageIdFor(order, display, conceptId);

        if (await inbox.AlreadyProcessedAsync(messageId, InboxSource, cancellationToken))
            return;

        var outcome = await ApplyAsync(
            dbContext, order, display, conceptId, concept?.AntimicrobialLevel, receivedAt, reservations, routing, cancellationToken);

        await inbox.MarkProcessedAsync(messageId, InboxSource, InboxMessageType, outcome, cancellationToken);
    }

    private static async Task<string> ApplyAsync(
        IApplicationDbContext dbContext,
        MedicationOrder order,
        string display,
        Guid? conceptId,
        AntimicrobialRestrictionLevel? antimicrobialLevel,
        DateTimeOffset receivedAt,
        IPharmacyReservationService? reservations,
        IPharmacyRoutingService? routing,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.PharmacyOrders
            .FirstOrDefaultAsync(p => p.MedicationOrderId == order.Id && p.IsCurrentVersion, cancellationToken);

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
                instructions: order.Instructions,
                // The catalogue item, not only its text: pharmacy's dose checks read dosing
                // semantics off it rather than re-parsing the string (HIS-105).
                frequencyItemId: order.FrequencyItemId);

            // Stewardship hears about a restricted antimicrobial the moment it enters the queue (spec §23).
            if (antimicrobialLevel is { } level)
                created.RaiseRestrictedAntimicrobialRequested(level);

            // Which pharmacy this belongs to, by rule rather than by whoever picks it up (spec §4;
            // HIS-091). No rule matching leaves the order unassigned, exactly as before this existed:
            // a hospital with one pharmacy and no rules is not made worse off.
            if (routing is not null)
            {
                var routed = await routing.RouteOrderAsync(created, receivedAt, cancellationToken);

                if (routed.PharmacyLocationId is { } locationId)
                    created.RouteToLocation(locationId, routed.RoutingRuleId, routed.Reason, receivedAt);
            }

            dbContext.PharmacyOrders.Add(created);

            return "created";
        }

        // A discontinued or cancelled clinical order must stop future dispensing while leaving what
        // has already been dispensed intact (spec §15).
        if (order.Status is MedicationOrderStatus.Discontinued or MedicationOrderStatus.Cancelled)
        {
            // Stock held for an order nobody will dispense goes back to the shelf (spec §8.1; HIS-074).
            // Released first, while the order is still open: the release path ignores a closed one.
            if (reservations is not null)
                await reservations.ReleaseForOrderAsync(existing, expired: false, cancellationToken);

            // An outpatient prescription on a stopped order stops with it: the repeats it still
            // carried are not collectable (spec §13; HIS-083).
            var prescription = await dbContext.OutpatientPrescriptions
                .FirstOrDefaultAsync(p => p.PharmacyOrderId == existing.Id, cancellationToken);

            prescription?.Cancel();

            if (order.Status is MedicationOrderStatus.Discontinued)
            {
                existing.Discontinue(receivedAt, order.DiscontinuationReason);

                return "discontinued";
            }

            existing.Cancel(receivedAt);

            return "cancelled";
        }

        if (existing.IsClosed)
            return "ignored-closed";

        if (order.Status is MedicationOrderStatus.OnHold)
        {
            existing.HoldForPrescriber(receivedAt);

            return "held";
        }

        var resumed = existing.Status is PharmacyOrderStatus.OnHold;

        if (resumed)
            existing.Resume(receivedAt);

        if (!HasClinicallySignificantChange(existing, order, display, conceptId))
            return resumed ? "resumed" : "no-change";

        // The amendment is a new version, not a rewrite: v1 keeps its text, its verification and its
        // dispenses, and v2 goes back into the queue to be reviewed on its own merits (spec §15).
        if (reservations is not null)
            await reservations.ReleaseForOrderAsync(existing, expired: false, cancellationToken);

        var next = existing.Amend(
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
            order.Instructions,
            // The EMR order carries no amendment reason field; pharmacy does not invent one.
            amendmentReason: null,
            frequencyItemId: order.FrequencyItemId);

        if (antimicrobialLevel is { } amendedLevel && conceptId is not null)
            next.RaiseRestrictedAntimicrobialRequested(amendedLevel);

        dbContext.PharmacyOrders.Add(next);

        return $"amended-v{next.OrderVersion}";
    }

    /// <summary>
    /// The idempotency key for one EMR order message (spec §40.2). These events are raised in-process
    /// and carry no transport id, so the key is the clinical order plus the state that was saved:
    /// <c>RowVersion</c> rotates on every write to the order, so a genuine
    /// second transition -- held, then resumed, then held again -- gets a new key, while a
    /// re-delivery of the same event reads the same row and gets the same one. The content
    /// fingerprint is there so a message still deduplicates if the row was written without the audit
    /// interceptor stamping a version.
    /// </summary>
    private static string MessageIdFor(MedicationOrder order, string display, Guid? conceptId)
    {
        var version = order.RowVersion.Length > 0
            ? Convert.ToHexString(order.RowVersion)
            : (order.UpdatedAt ?? order.CreatedAt).UtcTicks.ToString("D19");

        var content = string.Join(
            '|',
            order.Status,
            display,
            conceptId,
            order.Route,
            order.Dose,
            order.DoseValue,
            order.DoseUnitItemId,
            order.Frequency,
            order.StartDate,
            order.EndDate,
            order.Instructions,
            order.DiscontinuationReason);

        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)))[..32];

        return $"medication-order:{order.Id:N}:{version}:{fingerprint}";
    }

    /// <summary>
    /// Only a change to what is actually given creates a version. Without this, any unrelated touch of
    /// the clinical order would supersede a valid, verified queue entry for no clinical reason.
    /// </summary>
    private static bool HasClinicallySignificantChange(
        PharmacyOrder existing, MedicationOrder order, string display, Guid? conceptId) =>
        existing.MedicationConceptId != conceptId
        || !string.Equals(existing.MedicationDisplay, display, StringComparison.Ordinal)
        || existing.Route != order.Route
        || existing.DoseValue != order.DoseValue
        || existing.DoseUnitItemId != order.DoseUnitItemId
        || !string.Equals(existing.DoseDisplay, order.Dose, StringComparison.Ordinal)
        || existing.FrequencyItemId != order.FrequencyItemId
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
    IApplicationDbContext dbContext, IDateTimeProvider clock, IInboxGuard inbox, IPharmacyRoutingService routing)
    : INotificationHandler<DomainEventNotification<MedicationOrderPrescribedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<MedicationOrderPrescribedDomainEvent> notification, CancellationToken cancellationToken)
    {
        await PharmacyOrderIntake.SyncAsync(
            dbContext, inbox, notification.DomainEvent.MedicationOrderId, clock.UtcNow, cancellationToken, routing: routing);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Keeps the queue in step when the clinical order is held, resumed, discontinued or cancelled
/// (spec §15). Amendments to dose/route/frequency reach pharmacy through the same path, and become a
/// new version of the queue entry rather than an overwrite (HIS-082).
/// </summary>
public sealed class MedicationOrderStatusChangedPharmacyIntakeHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IPharmacyReservationService reservations, IInboxGuard inbox,
    IPharmacyRoutingService routing)
    : INotificationHandler<DomainEventNotification<MedicationOrderStatusChangedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<MedicationOrderStatusChangedDomainEvent> notification, CancellationToken cancellationToken)
    {
        await PharmacyOrderIntake.SyncAsync(
            dbContext, inbox, notification.DomainEvent.MedicationOrderId, clock.UtcNow, cancellationToken, reservations, routing);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
