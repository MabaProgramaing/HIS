using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;

/// <summary>
/// Clinical decision support at the point of prescribing (spec §61, §62). Reacts to
/// MedicationOrderPrescribedDomainEvent rather than reaching into the prescribe handler.
///
/// Five checks run. Two are structural and always work: an exact duplicate of an active order, and
/// a second drug from the same therapeutic class. Three consult the knowledge base the hospital's
/// pharmacy owns -- drug interactions, allergy cross-reactivity, and dose ranges -- and produce
/// nothing at all when it is empty. That silence is deliberate: the system will not invent
/// pharmacology. The allergen text match is kept as a backstop because it catches the obvious case
/// with no knowledge base at all, and it says in the alert that it is a name match.
///
/// Nothing here entitles anyone to read the absence of an alert as clearance.
/// </summary>
public sealed class MedicationOrderPrescribedClinicalAlertRuleHandler(IApplicationDbContext dbContext)
    : INotificationHandler<DomainEventNotification<MedicationOrderPrescribedDomainEvent>>
{
    private const int RuleVersion = 2;
    private const string Source = nameof(MedicationOrderPrescribedClinicalAlertRuleHandler);

    public async Task Handle(DomainEventNotification<MedicationOrderPrescribedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        var order = await dbContext.MedicationOrders.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == domainEvent.MedicationOrderId, cancellationToken);

        if (order is null)
            return;

        var otherActiveOrders = await dbContext.MedicationOrders.AsNoTracking()
            .Where(m => m.PatientId == order.PatientId
                && m.Id != order.Id
                && m.Status == MedicationOrderStatus.Active)
            .ToListAsync(cancellationToken);

        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == order.PatientId && a.Status == AllergyStatus.Active)
            .ToListAsync(cancellationToken);

        await EvaluateAllergyTextMatch(order, allergies, cancellationToken);
        await EvaluateAllergyCrossReactivity(order, allergies, cancellationToken);
        EvaluateDuplicateOrder(order, otherActiveOrders);
        await EvaluateDuplicateTherapeuticClass(order, otherActiveOrders, cancellationToken);
        await EvaluateInteractions(order, otherActiveOrders, cancellationToken);
        await EvaluateDoseRange(order, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EvaluateAllergyTextMatch(MedicationOrder order, List<Allergy> allergies, CancellationToken cancellationToken)
    {
        var matched = allergies.FirstOrDefault(allergy =>
            order.MedicationName.Contains(allergy.Allergen, StringComparison.OrdinalIgnoreCase)
            || allergy.Allergen.Contains(order.MedicationName, StringComparison.OrdinalIgnoreCase));

        if (matched is null)
            return;

        Add(order, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical,
            $"'{order.MedicationName}' was prescribed and its name matches the patient's recorded allergy to '{matched.Allergen}' ({matched.ReactionDescription}).",
            "Verify with the prescriber before administration. This is a name match, not a pharmacological cross-reactivity check.");

        await Task.CompletedTask;
    }

    private async Task EvaluateAllergyCrossReactivity(MedicationOrder order, List<Allergy> allergies, CancellationToken cancellationToken)
    {
        var allergenItemIds = allergies
            .Where(allergy => allergy.AllergenItemId is not null)
            .Select(allergy => allergy.AllergenItemId!.Value)
            .Distinct()
            .ToList();

        if (allergenItemIds.Count == 0)
            return;

        var therapeuticClassId = await TherapeuticClassOf(order.MedicationDefinitionId, cancellationToken);

        var rules = await dbContext.AllergyCrossReactivityRules.AsNoTracking()
            .Where(rule => rule.IsActive && allergenItemIds.Contains(rule.AllergenItemId))
            .ToListAsync(cancellationToken);

        foreach (var rule in rules)
        {
            var applies =
                (rule.MedicationDefinitionId is not null && rule.MedicationDefinitionId == order.MedicationDefinitionId)
                || (rule.TherapeuticClassItemId is not null && therapeuticClassId is not null && rule.TherapeuticClassItemId == therapeuticClassId);

            if (!applies)
                continue;

            Add(order, ClinicalAlertType.AllergyCrossReactivity, rule.Severity,
                $"'{order.MedicationName}' may cross-react with the patient's recorded allergy to '{rule.AllergenLabel}' ({rule.MedicationLabel}).",
                $"{rule.Note ?? "Confirm with pharmacy before administration."} Rule source: {rule.Source}.");
        }
    }

    private void EvaluateDuplicateOrder(MedicationOrder order, List<MedicationOrder> otherActiveOrders)
    {
        var duplicate = otherActiveOrders.FirstOrDefault(other =>
            string.Equals(other.MedicationName, order.MedicationName, StringComparison.OrdinalIgnoreCase));

        if (duplicate is null)
            return;

        Add(order, ClinicalAlertType.DuplicateOrder, ClinicalAlertSeverity.Warning,
            $"The patient already has another active order for '{order.MedicationName}' ({duplicate.Dose} {duplicate.Frequency}).",
            "Confirm this is not an unintentional duplicate prescription.");
    }

    private async Task EvaluateDuplicateTherapeuticClass(
        MedicationOrder order, List<MedicationOrder> otherActiveOrders, CancellationToken cancellationToken)
    {
        var therapeuticClassId = await TherapeuticClassOf(order.MedicationDefinitionId, cancellationToken);

        if (therapeuticClassId is null)
            return;

        var otherDefinitionIds = otherActiveOrders
            .Where(other => other.MedicationDefinitionId is not null && other.MedicationDefinitionId != order.MedicationDefinitionId)
            .Select(other => other.MedicationDefinitionId!.Value)
            .Distinct()
            .ToList();

        if (otherDefinitionIds.Count == 0)
            return;

        var sameClass = await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(definition => otherDefinitionIds.Contains(definition.Id) && definition.TherapeuticClassItemId == therapeuticClassId)
            .Select(definition => new { definition.Id, definition.NameEn, definition.TherapeuticClass })
            .ToListAsync(cancellationToken);

        if (sameClass.Count == 0)
            return;

        var names = string.Join(", ", sameClass.Select(definition => definition.NameEn));

        Add(order, ClinicalAlertType.DuplicateTherapeuticClass, ClinicalAlertSeverity.Warning,
            $"'{order.MedicationName}' is in the same therapeutic class ({sameClass[0].TherapeuticClass}) as an active order for {names}.",
            "Two drugs from one class are sometimes intended and sometimes an oversight. Confirm the intent.");
    }

    private async Task EvaluateInteractions(
        MedicationOrder order, List<MedicationOrder> otherActiveOrders, CancellationToken cancellationToken)
    {
        if (otherActiveOrders.Count == 0)
            return;

        var rules = await dbContext.DrugInteractionRules.AsNoTracking()
            .Where(rule => rule.IsActive)
            .ToListAsync(cancellationToken);

        if (rules.Count == 0)
            return;

        var definitionIds = otherActiveOrders
            .Where(other => other.MedicationDefinitionId is not null)
            .Select(other => other.MedicationDefinitionId!.Value)
            .Concat(order.MedicationDefinitionId is { } id ? [id] : Array.Empty<Guid>())
            .Distinct()
            .ToList();

        var classByDefinition = await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(definition => definitionIds.Contains(definition.Id))
            .Select(definition => new { definition.Id, definition.TherapeuticClassItemId })
            .ToDictionaryAsync(definition => definition.Id, definition => definition.TherapeuticClassItemId, cancellationToken);

        var ordered = Identity(order, classByDefinition);

        foreach (var other in otherActiveOrders)
        {
            var otherIdentity = Identity(other, classByDefinition);

            var rule = rules.FirstOrDefault(candidate =>
                Side(candidate.LeftMedicationDefinitionId, candidate.LeftTherapeuticClassItemId, ordered)
                && Side(candidate.RightMedicationDefinitionId, candidate.RightTherapeuticClassItemId, otherIdentity)
                || Side(candidate.LeftMedicationDefinitionId, candidate.LeftTherapeuticClassItemId, otherIdentity)
                && Side(candidate.RightMedicationDefinitionId, candidate.RightTherapeuticClassItemId, ordered));

            if (rule is null)
                continue;

            Add(order, ClinicalAlertType.DrugInteraction, rule.Severity,
                $"'{order.MedicationName}' interacts with the patient's active '{other.MedicationName}': {rule.Effect}",
                $"{rule.Management ?? "Review the combination before administration."} Rule source: {rule.Source}.");
        }
    }

    private async Task EvaluateDoseRange(MedicationOrder order, CancellationToken cancellationToken)
    {
        if (order.MedicationDefinitionId is not { } definitionId || order.DoseValue is not { } doseValue)
            return;

        var rules = await dbContext.MedicationDoseRules.AsNoTracking()
            .Where(rule => rule.IsActive && rule.MedicationDefinitionId == definitionId)
            .ToListAsync(cancellationToken);

        if (rules.Count == 0)
            return;

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(candidate => candidate.Id == order.PatientId)
            .Select(candidate => new { candidate.DateOfBirth })
            .FirstOrDefaultAsync(cancellationToken);

        int? ageYears = patient is null ? null : AgeInYears(patient.DateOfBirth);
        var weightKg = await LatestWeightKg(order.PatientId, cancellationToken);

        foreach (var rule in rules.Where(rule => rule.AppliesTo(order.Route, ageYears)))
        {
            // A rule written in mg cannot judge a dose written in mL.
            if (rule.DoseUnitItemId is not null && rule.DoseUnitItemId != order.DoseUnitItemId)
                continue;

            if (rule.Breach(doseValue, weightKg) is not { } breach)
                continue;

            Add(order, ClinicalAlertType.DoseOutOfRange, ClinicalAlertSeverity.Critical,
                $"'{order.MedicationName}' was prescribed at {doseValue:0.##} {rule.DoseUnitLabel}, which is {breach}.",
                $"Check the dose before administration. Rule source: {rule.Source}.");
        }
    }

    private async Task<Guid?> TherapeuticClassOf(Guid? medicationDefinitionId, CancellationToken cancellationToken)
    {
        if (medicationDefinitionId is not { } id)
            return null;

        return await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(definition => definition.Id == id)
            .Select(definition => definition.TherapeuticClassItemId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<decimal?> LatestWeightKg(Guid patientId, CancellationToken cancellationToken)
    {
        // Materialised before ordering: the SQLite test provider cannot translate ORDER BY over a
        // DateTimeOffset column.
        var weights = await dbContext.VitalSigns.AsNoTracking()
            .Where(vitals => vitals.PatientId == patientId && vitals.WeightKg != null)
            .Select(vitals => new { vitals.RecordedAt, vitals.WeightKg })
            .ToListAsync(cancellationToken);

        return weights.OrderByDescending(entry => entry.RecordedAt).FirstOrDefault()?.WeightKg;
    }

    private void Add(MedicationOrder order, ClinicalAlertType type, ClinicalAlertSeverity severity, string message, string recommendation) =>
        dbContext.ClinicalAlerts.Add(ClinicalAlert.Create(
            order.PatientId,
            type,
            severity,
            message,
            Source,
            RuleVersion,
            recommendation: recommendation,
            relatedEntityType: nameof(MedicationOrder),
            relatedEntityId: order.Id));

    private static (Guid? DefinitionId, Guid? ClassId) Identity(MedicationOrder order, Dictionary<Guid, Guid?> classByDefinition)
    {
        var classId = order.MedicationDefinitionId is { } id && classByDefinition.TryGetValue(id, out var value) ? value : null;
        return (order.MedicationDefinitionId, classId);
    }

    private static bool Side(Guid? ruleDefinitionId, Guid? ruleClassId, (Guid? DefinitionId, Guid? ClassId) identity) =>
        (ruleDefinitionId is not null && ruleDefinitionId == identity.DefinitionId)
        || (ruleClassId is not null && identity.ClassId is not null && ruleClassId == identity.ClassId);

    private static int AgeInYears(DateOnly dateOfBirth)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dateOfBirth.Year;

        return dateOfBirth > today.AddYears(-age) ? age - 1 : age;
    }
}
