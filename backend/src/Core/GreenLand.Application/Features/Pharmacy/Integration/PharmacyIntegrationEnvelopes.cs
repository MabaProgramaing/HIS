using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Integration;

/// <summary>
/// One function per Pharmacy domain event that maps it onto its versioned integration event
/// (spec §49.2, §49.3): the event type, aggregate, occurred-at and a minimal string payload --
/// identifiers and quantities, never clinical narrative -- with the current correlation id and
/// actor. HIS-059 pulled these out of the <c>*ToOutboxHandler</c> classes so that the two places
/// that need an envelope -- the saving-changes interceptor that writes the outbox row with the
/// aggregate, and the post-commit handler that delivers in-process -- cannot drift apart.
///
/// The four alertable events (HIS-057) carry their facility as a <see cref="FacilityResolver"/>
/// rather than a value: it lives on the pharmacy location's warehouse, and the interceptor must
/// not query mid-save. The publisher resolves it after the commit and writes it onto the row.
///
/// A domain event with no entry here is not an integration event; <see cref="TryBuild"/> says so
/// and the interceptor leaves it alone.
/// </summary>
public static class PharmacyIntegrationEnvelopes
{
    private static readonly Dictionary<Type, Func<IDomainEvent, ICorrelationContext, ICurrentUserService, StagedIntegrationEvent>> Builders = new()
    {
        [typeof(PharmacyOrderVerifiedDomainEvent)] = (e, c, u) => Plain(Build((PharmacyOrderVerifiedDomainEvent)e, c, u)),
        [typeof(ClarificationRequestedDomainEvent)] = (e, c, u) => Plain(Build((ClarificationRequestedDomainEvent)e, c, u)),
        [typeof(ClarificationResolvedDomainEvent)] = (e, c, u) => Plain(Build((ClarificationResolvedDomainEvent)e, c, u)),
        [typeof(DispenseFinalizedDomainEvent)] = (e, c, u) => Plain(Build((DispenseFinalizedDomainEvent)e, c, u)),
        [typeof(DispenseLineChargedDomainEvent)] = (e, c, u) => Plain(Build((DispenseLineChargedDomainEvent)e, c, u)),
        [typeof(DispenseDeliveredDomainEvent)] = (e, c, u) => Plain(Build((DispenseDeliveredDomainEvent)e, c, u)),
        [typeof(MedicationReturnedDomainEvent)] = (e, c, u) => Plain(Build((MedicationReturnedDomainEvent)e, c, u)),
        [typeof(MedicationWastedDomainEvent)] = (e, c, u) => Plain(Build((MedicationWastedDomainEvent)e, c, u)),
        [typeof(DispenseReversedDomainEvent)] = (e, c, u) => Plain(Build((DispenseReversedDomainEvent)e, c, u)),
        [typeof(DispenseLineChargeReversedDomainEvent)] = (e, c, u) => Plain(Build((DispenseLineChargeReversedDomainEvent)e, c, u)),
        [typeof(DischargeMedicationStatusChangedDomainEvent)] = (e, c, u) => Plain(Build((DischargeMedicationStatusChangedDomainEvent)e, c, u)),
        [typeof(RecallFollowUpCreatedDomainEvent)] = (e, c, u) => Build((RecallFollowUpCreatedDomainEvent)e, c, u),
        [typeof(RestrictedAntimicrobialRequestedDomainEvent)] = (e, c, u) => Build((RestrictedAntimicrobialRequestedDomainEvent)e, c, u),
        [typeof(MedicationShortageDeclaredDomainEvent)] = (e, c, u) => Build((MedicationShortageDeclaredDomainEvent)e, c, u),
        [typeof(ControlledDrugDiscrepancyOpenedDomainEvent)] = (e, c, u) => Build((ControlledDrugDiscrepancyOpenedDomainEvent)e, c, u),
        [typeof(FirstDoseOverdueDomainEvent)] = (e, c, u) => Build((FirstDoseOverdueDomainEvent)e, c, u),
    };

    /// <summary>Every domain event type that maps to an integration event.</summary>
    public static IReadOnlyCollection<Type> MappedEventTypes => Builders.Keys;

    public static bool TryBuild(
        IDomainEvent domainEvent,
        ICorrelationContext correlation,
        ICurrentUserService currentUser,
        [NotNullWhen(true)] out StagedIntegrationEvent? staged)
    {
        if (Builders.TryGetValue(domainEvent.GetType(), out var build))
        {
            staged = build(domainEvent, correlation, currentUser);
            return true;
        }

        staged = null;
        return false;
    }

    private static StagedIntegrationEvent Plain(IntegrationEvent envelope) => new(envelope);

    // ---- Verification -----------------------------------------------------------------------

    private static IntegrationEvent Build(PharmacyOrderVerifiedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
        PharmacyEnvelope.Build(PharmacyEventTypes.OrderVerified, "PharmacyVerification", e.PharmacyVerificationId, e.OccurredOn,
            new Dictionary<string, string>
            {
                ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                ["patientId"] = e.PatientId.ToString(),
                ["orderVersion"] = e.OrderVersion.ToString(CultureInfo.InvariantCulture),
                ["outcome"] = e.Outcome,
                ["clearsForDispensing"] = e.ClearsForDispensing.ToString(),
            },
            correlation, currentUser);

    private static IntegrationEvent Build(ClarificationRequestedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
        PharmacyEnvelope.Build(PharmacyEventTypes.ClarificationRequested, "PrescriberClarification", e.ClarificationId, e.OccurredOn,
            new Dictionary<string, string>
            {
                ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                ["patientId"] = e.PatientId.ToString(),
                // The prescriber to route the task to; the shared platform owns the routing itself.
                ["prescriberUserId"] = e.PrescriberUserId?.ToString() ?? string.Empty,
                ["issueType"] = e.IssueType,
            },
            correlation, currentUser);

    private static IntegrationEvent Build(ClarificationResolvedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
        PharmacyEnvelope.Build(PharmacyEventTypes.ClarificationResolved, "PrescriberClarification", e.ClarificationId, e.OccurredOn,
            new Dictionary<string, string>
            {
                ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                ["patientId"] = e.PatientId.ToString(),
            },
            correlation, currentUser);

    // ---- Dispensing ---------------------------------------------------------------------------

    private static IntegrationEvent Build(DispenseFinalizedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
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
            correlation, currentUser);

    /// <summary>
    /// The charge event Billing consumes (spec §41). One per dispensed line, keyed by the line id, so
    /// Billing can prevent duplicate charging on source-transaction identity rather than guesswork.
    /// </summary>
    private static IntegrationEvent Build(DispenseLineChargedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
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
            correlation, currentUser);

    private static IntegrationEvent Build(DispenseDeliveredDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
        PharmacyEnvelope.Build(PharmacyEventTypes.DispenseDelivered, "Dispense", e.DispenseId, e.OccurredOn,
            new Dictionary<string, string>
            {
                ["number"] = e.Number,
                ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
                ["patientId"] = e.PatientId.ToString(),
                ["receivedByUserId"] = e.ReceivedByUserId.ToString(),
            },
            correlation, currentUser);

    /// <summary>
    /// The credit event Billing consumes (spec §28, §41). References the original dispense line, so a
    /// credit matches the charge it reverses -- Pharmacy never edits an invoice.
    /// </summary>
    // ---- Discharge medication (spec §30; HIS-095) -------------------------------------------

    // The counts travel with the status so discharge planning can say "3 of 4 ready" rather than
    // only "not ready" -- the difference between a ward that can plan and a ward that has to ring.
    private static IntegrationEvent Build(DischargeMedicationStatusChangedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
        PharmacyEnvelope.Build(PharmacyEventTypes.DischargeMedicationStatus, "PharmacyDischargePlan", e.DischargePlanId, e.OccurredOn,
            new Dictionary<string, string>
            {
                ["patientId"] = e.PatientId.ToString(),
                ["encounterId"] = e.EncounterId.ToString(),
                ["status"] = e.Status,
                ["lineCount"] = e.LineCount.ToString(CultureInfo.InvariantCulture),
                ["suppliedCount"] = e.SuppliedCount.ToString(CultureInfo.InvariantCulture),
            },
            correlation, currentUser);

    private static IntegrationEvent Build(MedicationReturnedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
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
            correlation, currentUser);

    private static IntegrationEvent Build(MedicationWastedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser) =>
        PharmacyEnvelope.Build(PharmacyEventTypes.MedicationWasted, "PharmacyReturn", e.PharmacyReturnId, e.OccurredOn,
            new Dictionary<string, string>
            {
                ["dispenseLineId"] = e.DispenseLineId.ToString(),
                ["medicationConceptId"] = e.MedicationConceptId.ToString(),
                ["quantity"] = PharmacyEnvelope.Number(e.Quantity),
                ["isControlled"] = e.IsControlled.ToString(),
                ["witnessUserId"] = e.WitnessUserId?.ToString() ?? string.Empty,
            },
            correlation, currentUser);

    /// <summary>
    /// The correction reversal (spec §28, HIS-056). Header-level, like the finalization it undoes;
    /// the witness rides along because the controlled-drug register entry names the same person.
    /// </summary>
    private static IntegrationEvent Build(DispenseReversedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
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

        return PharmacyEnvelope.Build(PharmacyEventTypes.DispenseReversed, "Dispense", e.DispenseId, e.OccurredOn, payload, correlation, currentUser);
    }

    /// <summary>
    /// The credit Billing consumes (spec §41, HIS-056): one per reversed line, aggregate id = the line
    /// id, exactly as the charge was keyed, so Billing credits by identity rather than by matching.
    /// </summary>
    private static IntegrationEvent Build(DispenseLineChargeReversedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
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
            // The charge being credited, spelled out (spec §28; HIS-093).
            ["originalChargeSourceId"] = e.OriginalChargeSourceId.ToString(),
        };

        if (e.ReversalInventoryTransactionId is { } reversal)
            payload["reversalInventoryTransactionId"] = reversal.ToString();

        if (e.PharmacyReturnId is { } returnId)
            payload["pharmacyReturnId"] = returnId.ToString();

        return PharmacyEnvelope.Build(PharmacyEventTypes.DispenseLineChargeReversed, "DispenseLine", e.DispenseLineId, e.OccurredOn, payload, correlation, currentUser);
    }

    // ---- Alertable events (spec §23, §39, HIS-057): facility resolved after the commit ----------

    private static StagedIntegrationEvent Build(RecallFollowUpCreatedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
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

        var envelope = PharmacyEnvelope.Build(PharmacyEventTypes.RecallFollowUpCreated, "RecallFollowUp", e.RecallFollowUpId, e.OccurredOn,
            payload, correlation, currentUser);

        return new StagedIntegrationEvent(envelope, (db, ct) => e.DispenseLineId is not null
            ? PharmacyFacility.ForDispenseLineAsync(db, e.DispenseLineId, ct)
            : PharmacyFacility.ForPreparationAsync(db, e.CompoundedPreparationId, ct));
    }

    private static StagedIntegrationEvent Build(RestrictedAntimicrobialRequestedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        var payload = new Dictionary<string, string>
        {
            ["patientId"] = e.PatientId.ToString(),
            ["encounterId"] = e.EncounterId.ToString(),
            ["medicationConceptId"] = e.MedicationConceptId.ToString(),
            ["restrictionLevel"] = e.RestrictionLevel,
        };

        if (e.PharmacyLocationId is { } location)
            payload["pharmacyLocationId"] = location.ToString();

        var envelope = PharmacyEnvelope.Build(PharmacyEventTypes.RestrictedAntimicrobialRequested, "PharmacyOrder", e.PharmacyOrderId, e.OccurredOn,
            payload, correlation, currentUser);

        return new StagedIntegrationEvent(envelope, (db, ct) => PharmacyFacility.ForLocationAsync(db, e.PharmacyLocationId, ct));
    }

    private static StagedIntegrationEvent Build(MedicationShortageDeclaredDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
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

        var envelope = PharmacyEnvelope.Build(PharmacyEventTypes.ShortageDeclared, "MedicationShortage", e.MedicationShortageId, e.OccurredOn,
            payload, correlation, currentUser);

        return new StagedIntegrationEvent(envelope, (db, ct) => PharmacyFacility.ForLocationAsync(db, e.PharmacyLocationId, ct));
    }

    private static StagedIntegrationEvent Build(FirstDoseOverdueDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        var payload = new Dictionary<string, string>
        {
            ["pharmacyOrderId"] = e.PharmacyOrderId.ToString(),
            ["patientId"] = e.PatientId.ToString(),
            ["priority"] = e.Priority,
            ["stage"] = e.Stage,
            // Whose problem it is. "Late" without "whose" produces a list both sides assume is the
            // other's, which is the failure mode this field exists to prevent.
            ["isPharmacySide"] = e.IsPharmacySide ? "true" : "false",
            ["minutesLate"] = e.MinutesLate.ToString(CultureInfo.InvariantCulture),
        };

        if (e.PharmacyLocationId is { } location)
            payload["pharmacyLocationId"] = location.ToString();

        var envelope = PharmacyEnvelope.Build(PharmacyEventTypes.FirstDoseOverdue, "FirstDoseTracking", e.FirstDoseTrackingId, e.OccurredOn,
            payload, correlation, currentUser);

        return new StagedIntegrationEvent(envelope, (db, ct) => PharmacyFacility.ForLocationAsync(db, e.PharmacyLocationId, ct));
    }

    private static StagedIntegrationEvent Build(ControlledDrugDiscrepancyOpenedDomainEvent e, ICorrelationContext correlation, ICurrentUserService currentUser)
    {
        var envelope = PharmacyEnvelope.Build(PharmacyEventTypes.ControlledDrugDiscrepancyOpened, "ControlledDrugDiscrepancy", e.DiscrepancyId, e.OccurredOn,
            new Dictionary<string, string>
            {
                ["number"] = e.Number,
                ["controlledDrugReconciliationId"] = e.ControlledDrugReconciliationId.ToString(),
                ["pharmacyLocationId"] = e.PharmacyLocationId.ToString(),
                ["medicationConceptId"] = e.MedicationConceptId.ToString(),
                ["variance"] = PharmacyEnvelope.Number(e.Variance),
                ["raisedByUserId"] = e.RaisedByUserId.ToString(),
            },
            correlation, currentUser);

        return new StagedIntegrationEvent(envelope, (db, ct) => PharmacyFacility.ForLocationAsync(db, e.PharmacyLocationId, ct));
    }
}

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

/// <summary>The pharmacy table, as the shared outbox interceptor and publisher see it (HIS-059).</summary>
public sealed class PharmacyEnvelopeSource : IIntegrationEnvelopeSource
{
    public IReadOnlyCollection<Type> MappedEventTypes => PharmacyIntegrationEnvelopes.MappedEventTypes;

    public bool TryBuild(IDomainEvent domainEvent, ICorrelationContext correlation, ICurrentUserService currentUser, out StagedIntegrationEvent? staged) =>
        PharmacyIntegrationEnvelopes.TryBuild(domainEvent, correlation, currentUser, out staged);
}
