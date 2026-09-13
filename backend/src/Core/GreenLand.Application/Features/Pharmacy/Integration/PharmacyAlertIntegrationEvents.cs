using System.Globalization;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Events.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Integration;

// ---- Alertable events (spec §23, §39, HIS-057) ---------------------------------------------------
//
// These carry the facility on the envelope, resolved from the pharmacy location's warehouse, so a
// site-specific alert rule can override the group-wide one. The lookups are one row each and run
// after the aggregate saved, on the same context.

/// <summary>Which facility a pharmacy fact belongs to: the location's warehouse says (spec §3).</summary>
internal static class PharmacyFacility
{
    internal static async Task<Guid?> ForLocationAsync(IApplicationDbContext dbContext, Guid? pharmacyLocationId, CancellationToken cancellationToken)
    {
        if (pharmacyLocationId is not { } locationId)
            return null;

        return await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == locationId)
            .Select(l => dbContext.Warehouses.Where(w => w.Id == l.WarehouseId).Select(w => w.FacilityId).FirstOrDefault())
            .FirstOrDefaultAsync(cancellationToken);
    }

    internal static async Task<Guid?> ForDispenseLineAsync(IApplicationDbContext dbContext, Guid? dispenseLineId, CancellationToken cancellationToken)
    {
        if (dispenseLineId is not { } lineId)
            return null;

        var locationId = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.Id == lineId)
            .Select(l => dbContext.Dispenses.Where(d => d.Id == l.DispenseId).Select(d => (Guid?)d.PharmacyLocationId).FirstOrDefault())
            .FirstOrDefaultAsync(cancellationToken);

        return await ForLocationAsync(dbContext, locationId, cancellationToken);
    }

    internal static async Task<Guid?> ForPreparationAsync(IApplicationDbContext dbContext, Guid? preparationId, CancellationToken cancellationToken)
    {
        if (preparationId is not { } id)
            return null;

        var locationId = await dbContext.CompoundedPreparations.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => (Guid?)p.PharmacyLocationId)
            .FirstOrDefaultAsync(cancellationToken);

        return await ForLocationAsync(dbContext, locationId, cancellationToken);
    }
}

public sealed class RecallFollowUpCreatedToOutboxHandler(
    IIntegrationEventPublisher publisher, IApplicationDbContext dbContext, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<RecallFollowUpCreatedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<RecallFollowUpCreatedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payload = new Dictionary<string, string>
        {
            ["productRecallId"] = e.ProductRecallId.ToString(),
            ["stockLotId"] = e.StockLotId.ToString(),
            ["quantity"] = PharmacyEnvelope.Number(e.Quantity),
        };

        if (e.PatientId is { } patient)
            payload["patientId"] = patient.ToString();

        if (e.DispenseLineId is { } line)
            payload["dispenseLineId"] = line.ToString();

        if (e.CompoundedPreparationId is { } preparation)
            payload["compoundedPreparationId"] = preparation.ToString();

        var facilityId = e.DispenseLineId is not null
            ? await PharmacyFacility.ForDispenseLineAsync(dbContext, e.DispenseLineId, cancellationToken)
            : await PharmacyFacility.ForPreparationAsync(dbContext, e.CompoundedPreparationId, cancellationToken);

        await publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.RecallFollowUpCreated, "RecallFollowUp", e.RecallFollowUpId, e.OccurredOn,
                payload, correlation, currentUser, facilityId),
            cancellationToken);
    }
}

public sealed class RestrictedAntimicrobialRequestedToOutboxHandler(
    IIntegrationEventPublisher publisher, IApplicationDbContext dbContext, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<RestrictedAntimicrobialRequestedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<RestrictedAntimicrobialRequestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payload = new Dictionary<string, string>
        {
            ["patientId"] = e.PatientId.ToString(),
            ["encounterId"] = e.EncounterId.ToString(),
            ["medicationConceptId"] = e.MedicationConceptId.ToString(),
            ["restrictionLevel"] = e.RestrictionLevel,
        };

        if (e.PharmacyLocationId is { } location)
            payload["pharmacyLocationId"] = location.ToString();

        var facilityId = await PharmacyFacility.ForLocationAsync(dbContext, e.PharmacyLocationId, cancellationToken);

        await publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.RestrictedAntimicrobialRequested, "PharmacyOrder", e.PharmacyOrderId, e.OccurredOn,
                payload, correlation, currentUser, facilityId),
            cancellationToken);
    }
}

public sealed class MedicationShortageDeclaredToOutboxHandler(
    IIntegrationEventPublisher publisher, IApplicationDbContext dbContext, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<MedicationShortageDeclaredDomainEvent>>
{
    public async Task Handle(DomainEventNotification<MedicationShortageDeclaredDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payload = new Dictionary<string, string>
        {
            ["medicationConceptId"] = e.MedicationConceptId.ToString(),
            ["severity"] = e.Severity,
            ["startDate"] = e.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };

        if (e.MedicationProductId is { } product)
            payload["medicationProductId"] = product.ToString();

        if (e.PharmacyLocationId is { } location)
            payload["pharmacyLocationId"] = location.ToString();

        if (e.ExpectedResolutionDate is { } expected)
            payload["expectedResolutionDate"] = expected.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var facilityId = await PharmacyFacility.ForLocationAsync(dbContext, e.PharmacyLocationId, cancellationToken);

        await publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.ShortageDeclared, "MedicationShortage", e.MedicationShortageId, e.OccurredOn,
                payload, correlation, currentUser, facilityId),
            cancellationToken);
    }
}

public sealed class ControlledDrugDiscrepancyOpenedToOutboxHandler(
    IIntegrationEventPublisher publisher, IApplicationDbContext dbContext, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<ControlledDrugDiscrepancyOpenedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ControlledDrugDiscrepancyOpenedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var facilityId = await PharmacyFacility.ForLocationAsync(dbContext, e.PharmacyLocationId, cancellationToken);

        await publisher.PublishAsync(
            PharmacyEnvelope.Build(PharmacyEventTypes.ControlledDrugDiscrepancyOpened, "ControlledDrugDiscrepancy", e.DiscrepancyId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["number"] = e.Number,
                    ["controlledDrugReconciliationId"] = e.ControlledDrugReconciliationId.ToString(),
                    ["pharmacyLocationId"] = e.PharmacyLocationId.ToString(),
                    ["medicationConceptId"] = e.MedicationConceptId.ToString(),
                    ["variance"] = PharmacyEnvelope.Number(e.Variance),
                    ["raisedByUserId"] = e.RaisedByUserId.ToString(),
                },
                correlation, currentUser, facilityId),
            cancellationToken);
    }
}
