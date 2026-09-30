using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Routing;

// ---- Service routing (spec §4, §14; HIS-091) ----------------------------------------------------
//
// Until now an order arrived with no location and somebody assigned it by hand. That works while
// there is one pharmacy; it stops working the moment there is a theatre satellite that takes the
// cytotoxics, an outpatient window that takes the discharge scripts, and a main store that is the
// only thing open at night.
//
// Rules are ordered and the first match wins. Rules that all apply and are then combined by a score
// are rules nobody can predict, and "why did this go there" is the question this feature exists to
// answer — so the answer is a rule number, a rule name, and the sentence stored on the order.

/// <param name="Reason">Why this location, in the words a pharmacist reads on the order.</param>
/// <param name="WasAfterHoursFallback">The matched rule's target was closed and its fallback took the order.</param>
public sealed record RoutingOutcome(
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    Guid? RoutingRuleId,
    string? RoutingRuleName,
    string Reason,
    bool WasAfterHoursFallback);

/// <summary>What the engine needs to know about an order. Read once, so a test can hand it over directly.</summary>
public sealed record RoutingRequest(
    EncounterType? EncounterType,
    OrderPriority Priority,
    RoutedMedicationClass[] MedicationClasses,
    Guid? WardId,
    Guid? FacilityId);

public interface IPharmacyRoutingService
{
    /// <summary>Chooses a location for an order, or explains why it could not.</summary>
    Task<RoutingOutcome> RouteAsync(RoutingRequest request, DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Reads the routing inputs off a pharmacy order and routes it.</summary>
    Task<RoutingOutcome> RouteOrderAsync(PharmacyOrder order, DateTimeOffset at, CancellationToken cancellationToken);
}

public sealed class PharmacyRoutingService(IApplicationDbContext dbContext) : IPharmacyRoutingService
{
    public const string NoRuleMatched = "No routing rule matched; the order is waiting for a pharmacist to assign it.";

    public async Task<RoutingOutcome> RouteOrderAsync(
        PharmacyOrder order, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var encounterType = await dbContext.Encounters.AsNoTracking()
            .Where(e => e.Id == order.EncounterId)
            .Select(e => (EncounterType?)e.EncounterType)
            .FirstOrDefaultAsync(cancellationToken);

        // The patient's ward, where they are on one: "this ward is served by that satellite" is the
        // commonest rule a hospital writes.
        var wardId = await dbContext.Admissions.AsNoTracking()
            .Where(a => a.PatientId == order.PatientId && a.Status == AdmissionStatus.Active)
            .Select(a => (Guid?)a.WardId)
            .FirstOrDefaultAsync(cancellationToken);

        var classes = await ClassesOfAsync(dbContext, order.MedicationConceptId, cancellationToken);

        return await RouteAsync(
            new RoutingRequest(encounterType, order.Priority, classes, wardId, FacilityId: null), at, cancellationToken);
    }

    public async Task<RoutingOutcome> RouteAsync(
        RoutingRequest request, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var rules = (await dbContext.RoutingRules.AsNoTracking()
                .Where(r => r.IsActive && (r.FacilityId == null || r.FacilityId == request.FacilityId))
                .ToListAsync(cancellationToken))
            .OrderBy(r => r.Sequence)
            .ThenBy(r => r.CreatedAt)
            .ToList();

        if (rules.Count == 0)
            return new RoutingOutcome(null, null, null, null, NoRuleMatched, false);

        var targetIds = rules.Select(r => r.TargetPharmacyLocationId).Distinct().ToList();

        var targets = await dbContext.PharmacyLocations.AsNoTracking()
            .Include(l => l.Hours)
            .Where(l => targetIds.Contains(l.Id))
            .ToListAsync(cancellationToken);

        // Every target's fallback is a location the engine may choose, so it belongs in the read too.
        var fallbackIds = targets
            .Where(l => l.AfterHoursFallbackLocationId is not null)
            .Select(l => l.AfterHoursFallbackLocationId!.Value)
            .Where(id => !targetIds.Contains(id))
            .Distinct()
            .ToList();

        var fallbacks = fallbackIds.Count == 0
            ? []
            : await dbContext.PharmacyLocations.AsNoTracking()
                .Include(l => l.Hours)
                .Where(l => fallbackIds.Contains(l.Id))
                .ToListAsync(cancellationToken);

        var byId = targets.Concat(fallbacks).ToDictionary(l => l.Id);

        foreach (var rule in rules)
        {
            if (!rule.Matches(request.EncounterType, request.Priority, request.MedicationClasses, request.WardId))
                continue;

            if (!byId.TryGetValue(rule.TargetPharmacyLocationId, out var target) || !target.IsActive)
                continue;

            // A medicine the target may not hold is not a routing decision to make quietly: the rule
            // that sent a cytotoxic to a location that cannot prepare one is a mistake in the rules,
            // and skipping to the next rule is how it gets caught rather than acted on.
            if (!Permits(target, request.MedicationClasses))
                continue;

            if (!rule.RequiresTargetOpen || target.IsOpenAt(at))
                return new RoutingOutcome(target.Id, target.NameEn, rule.Id, rule.Name, $"Rule {rule.Sequence}: {rule.Name}", false);

            // Closed. The location's own fallback takes it if there is one and it can hold this.
            if (target.AfterHoursFallbackLocationId is { } fallbackId
                && byId.TryGetValue(fallbackId, out var fallback)
                && fallback.IsActive
                && Permits(fallback, request.MedicationClasses))
            {
                return new RoutingOutcome(
                    fallback.Id, fallback.NameEn, rule.Id, rule.Name,
                    $"Rule {rule.Sequence}: {rule.Name} — {target.NameEn} is closed, so its after-hours fallback took it.",
                    true);
            }

            // No fallback: try the next rule rather than queueing the order at a locked door.
        }

        return new RoutingOutcome(null, null, null, null, NoRuleMatched, false);
    }

    /// <summary>Whether a location is allowed to hold every class this order belongs to.</summary>
    private static bool Permits(PharmacyLocation location, RoutedMedicationClass[] classes) =>
        classes.All(c => c switch
        {
            RoutedMedicationClass.Controlled => location.AllowsControlledDrugs,
            RoutedMedicationClass.Hazardous => location.AllowsHazardous,
            RoutedMedicationClass.Compounded => location.AllowsCompounding,
            _ => true,
        });

    /// <summary>Which routed classes a medicine belongs to. A medicine can be several at once.</summary>
    public static async Task<RoutedMedicationClass[]> ClassesOfAsync(
        IApplicationDbContext dbContext, Guid? medicationConceptId, CancellationToken cancellationToken)
    {
        if (medicationConceptId is not { } conceptId)
            return [];

        var concept = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == conceptId)
            .Select(c => new { c.IsControlled, c.IsHazardous, c.IsHighAlert, c.AntimicrobialLevel })
            .FirstOrDefaultAsync(cancellationToken);

        if (concept is null)
            return [];

        var classes = new List<RoutedMedicationClass>();

        if (concept.IsControlled)
            classes.Add(RoutedMedicationClass.Controlled);

        if (concept.IsHazardous)
            classes.Add(RoutedMedicationClass.Hazardous);

        if (concept.IsHighAlert)
            classes.Add(RoutedMedicationClass.HighAlert);

        if (concept.AntimicrobialLevel is AntimicrobialRestrictionLevel.Restricted
            or AntimicrobialRestrictionLevel.ApprovalRequired)
        {
            classes.Add(RoutedMedicationClass.RestrictedAntimicrobial);
        }

        return [.. classes];
    }
}

/// <summary>
/// Records an action taken while the pharmacy was closed (spec §14; HIS-091). Static, like the other
/// pharmacy gates, so the verification, dispense and register paths can call it without another
/// constructor argument each.
///
/// Recording is never a refusal. A night pharmacist who has to verify a STAT order at 3 a.m. must be
/// able to; what the hospital needs is the record, and a block here would only teach people to do it
/// on paper.
/// </summary>
public static class AfterHoursStamp
{
    public static async Task<AfterHoursEvent?> RecordIfClosedAsync(
        IApplicationDbContext dbContext,
        Guid? pharmacyLocationId,
        AfterHoursAction action,
        Guid userId,
        DateTimeOffset at,
        CancellationToken cancellationToken,
        Guid? pharmacyOrderId = null,
        Guid? patientId = null,
        Guid? overrideReasonItemId = null)
    {
        if (pharmacyLocationId is not { } locationId)
            return null;

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Include(l => l.Hours)
            .FirstOrDefaultAsync(l => l.Id == locationId, cancellationToken);

        if (location is null || location.IsOpenAt(at))
            return null;

        var stamped = AfterHoursEvent.Record(
            locationId, action, userId, at, pharmacyOrderId, patientId, overrideReasonItemId, location.HoursSummary());

        dbContext.AfterHoursEvents.Add(stamped);

        return stamped;
    }

    /// <summary>Whether this location demands a coded reason for working out of hours right now.</summary>
    public static async Task<bool> RequiresReasonAsync(
        IApplicationDbContext dbContext, Guid? pharmacyLocationId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (pharmacyLocationId is not { } locationId)
            return false;

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .Include(l => l.Hours)
            .FirstOrDefaultAsync(l => l.Id == locationId, cancellationToken);

        return location is not null && location.RequiresAfterHoursOverrideReason && !location.IsOpenAt(at);
    }
}
