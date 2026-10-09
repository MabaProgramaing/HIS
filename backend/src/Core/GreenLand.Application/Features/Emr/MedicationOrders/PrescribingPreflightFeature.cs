using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationOrders;

// Prescribing preflight (spec §30, §86). Until now every safety verdict arrived AFTER the order was
// signed: the decision-support rules fired on the prescribed event and landed in the alerts tab,
// and the formulary said nothing until a pharmacist bounced the order back. This runs the same
// checks at the moment of prescribing -- while the dose can still be changed -- and adds what only
// pharmacy knows: formulary status and restrictions, an active shortage, and the alternatives the
// hospital actually stocks. Advisory, not blocking: the prescriber sees the verdicts and decides.

/// <summary>What the prescriber has typed so far. Route optional -- checks that need it skip quietly.</summary>
public sealed record PrescriptionProposal(
    Guid PatientId,
    Guid? MedicationDefinitionId,
    string MedicationName,
    decimal? DoseValue,
    Guid? DoseUnitItemId,
    MedicationRoute? Route,
    // Set when re-evaluating an existing order so it does not collide with itself.
    Guid? ExcludeOrderId = null);

/// <summary>One safety verdict. Type mirrors <see cref="ClinicalAlertType"/> names so the alert handler can map back.</summary>
public sealed record PreflightFindingDto(string Type, string Severity, string Message, string Recommendation);

public sealed record FormularyRestrictionDto(string RestrictionType, string? Detail);

public sealed record FormularyVerdictDto(
    string Status,
    bool RequiresApproval,
    IReadOnlyList<FormularyRestrictionDto> Restrictions);

public sealed record ShortageNoticeDto(string Severity, DateOnly? ExpectedResolutionDate, string? Guidance);

public sealed record MedicationAlternativeDto(string Name, string AlternativeType, bool RequiresPrescriberApproval, string? Notes);

public sealed record PrescribingPreflightDto(
    IReadOnlyList<PreflightFindingDto> Findings,
    // Null when the medication has no linked pharmacy concept -- pharmacy will queue it unmapped.
    FormularyVerdictDto? Formulary,
    ShortageNoticeDto? Shortage,
    IReadOnlyList<MedicationAlternativeDto> Alternatives,
    // False means a pharmacist must hand-map this order before it can be verified.
    bool ResolvesToPharmacyConcept);

public sealed record GetPrescribingPreflightQuery(
    Guid PatientId,
    Guid? MedicationDefinitionId,
    string MedicationName,
    decimal? DoseValue,
    Guid? DoseUnitItemId,
    MedicationRoute? Route) : IQuery<Result<PrescribingPreflightDto>>, IRequirePermission
{
    public string PermissionCode => "emr:medications:write";
}

public sealed class GetPrescribingPreflightQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPrescribingPreflightQuery, Result<PrescribingPreflightDto>>
{
    public async Task<Result<PrescribingPreflightDto>> Handle(
        GetPrescribingPreflightQuery request, CancellationToken cancellationToken)
    {
        var proposal = new PrescriptionProposal(
            request.PatientId, request.MedicationDefinitionId, request.MedicationName,
            request.DoseValue, request.DoseUnitItemId, request.Route);

        var findings = await PrescribingCheckEvaluator.EvaluateAsync(dbContext, proposal, cancellationToken);

        FormularyVerdictDto? formulary = null;
        ShortageNoticeDto? shortage = null;
        var alternatives = new List<MedicationAlternativeDto>();
        Guid? conceptId = null;

        if (request.MedicationDefinitionId is { } definitionId)
        {
            conceptId = await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.MedicationDefinitionId == definitionId && c.IsActive)
                .Select(c => (Guid?)c.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (conceptId is { } concept)
        {
            // Effective-dated: the verdict is the entry in force today, not the latest row.
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            var entry = await dbContext.FormularyEntries.AsNoTracking()
                .Where(f => f.MedicationConceptId == concept
                    && f.EffectiveFrom <= today
                    && (f.EffectiveTo == null || f.EffectiveTo >= today))
                .OrderByDescending(f => f.Version)
                .FirstOrDefaultAsync(cancellationToken);

            if (entry is not null)
            {
                var restrictions = await dbContext.FormularyRestrictions.AsNoTracking()
                    .Where(r => r.FormularyEntryId == entry.Id)
                    .Select(r => new FormularyRestrictionDto(r.RestrictionType.ToString(), r.Notes))
                    .ToListAsync(cancellationToken);

                formulary = new FormularyVerdictDto(entry.Status.ToString(), entry.RequiresApproval, restrictions);
            }

            var activeShortage = await dbContext.MedicationShortages.AsNoTracking()
                .Where(s => s.MedicationConceptId == concept && s.EndDate == null)
                .FirstOrDefaultAsync(cancellationToken);

            if (activeShortage is not null)
            {
                shortage = new ShortageNoticeDto(
                    activeShortage.Severity.ToString(), activeShortage.ExpectedResolutionDate, activeShortage.Guidance);
            }

            // Alternatives matter exactly when this drug is hard to give: off-formulary or short.
            var offerAlternatives =
                shortage is not null
                || formulary is null
                || formulary.Status is not (nameof(FormularyStatus.Formulary)) and not (nameof(FormularyStatus.Restricted));

            if (offerAlternatives)
            {
                alternatives = await (
                    from alternative in dbContext.MedicationAlternatives.AsNoTracking()
                    where alternative.MedicationConceptId == concept && alternative.IsActive
                    join alternativeConcept in dbContext.MedicationConcepts.AsNoTracking()
                        on alternative.AlternativeConceptId equals alternativeConcept.Id
                    orderby alternative.Rank
                    select new MedicationAlternativeDto(
                        alternativeConcept.GenericNameEn,
                        alternative.AlternativeType.ToString(),
                        alternative.RequiresPrescriberApproval,
                        alternative.Notes))
                    .Take(5)
                    .ToListAsync(cancellationToken);
            }
        }

        return Result.Success(new PrescribingPreflightDto(
            findings, formulary, shortage, alternatives, conceptId is not null));
    }
}

/// <summary>
/// The prescribing safety checks, shared between the preflight (before signing) and the clinical
/// alert handler (after the fact). One implementation, so the warning a prescriber sees while typing
/// and the alert that lands on the chart can never disagree.
///
/// Three checks consult the pharmacy-owned knowledge base and stay silent when it is empty -- the
/// system does not invent pharmacology. Two are structural and always work.
/// </summary>
public static class PrescribingCheckEvaluator
{
    public static async Task<IReadOnlyList<PreflightFindingDto>> EvaluateAsync(
        IApplicationDbContext dbContext, PrescriptionProposal proposal, CancellationToken cancellationToken)
    {
        var findings = new List<PreflightFindingDto>();

        var otherActiveOrders = await dbContext.MedicationOrders.AsNoTracking()
            .Where(m => m.PatientId == proposal.PatientId
                && m.Status == MedicationOrderStatus.Active
                && (proposal.ExcludeOrderId == null || m.Id != proposal.ExcludeOrderId))
            .ToListAsync(cancellationToken);

        var allergies = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.PatientId == proposal.PatientId && a.Status == AllergyStatus.Active)
            .ToListAsync(cancellationToken);

        EvaluateAllergyTextMatch(findings, proposal, allergies);
        await EvaluateAllergyCrossReactivity(findings, dbContext, proposal, allergies, cancellationToken);
        EvaluateDuplicateOrder(findings, proposal, otherActiveOrders);
        await EvaluateDuplicateTherapeuticClass(findings, dbContext, proposal, otherActiveOrders, cancellationToken);
        await EvaluateInteractions(findings, dbContext, proposal, otherActiveOrders, cancellationToken);
        await EvaluateDoseRange(findings, dbContext, proposal, cancellationToken);
        await EvaluateHighAlert(findings, dbContext, proposal, cancellationToken);

        return findings;
    }

    private static void EvaluateAllergyTextMatch(
        List<PreflightFindingDto> findings, PrescriptionProposal proposal, List<Allergy> allergies)
    {
        var matched = allergies.FirstOrDefault(allergy =>
            proposal.MedicationName.Contains(allergy.Allergen, StringComparison.OrdinalIgnoreCase)
            || allergy.Allergen.Contains(proposal.MedicationName, StringComparison.OrdinalIgnoreCase));

        if (matched is null)
            return;

        findings.Add(new PreflightFindingDto(
            nameof(ClinicalAlertType.AllergyWarning),
            nameof(ClinicalAlertSeverity.Critical),
            $"'{proposal.MedicationName}' matches the patient's recorded allergy to '{matched.Allergen}' ({matched.ReactionDescription}).",
            "Verify before prescribing. This is a name match, not a pharmacological cross-reactivity check."));
    }

    private static async Task EvaluateAllergyCrossReactivity(
        List<PreflightFindingDto> findings,
        IApplicationDbContext dbContext,
        PrescriptionProposal proposal,
        List<Allergy> allergies,
        CancellationToken cancellationToken)
    {
        var allergenItemIds = allergies
            .Where(allergy => allergy.AllergenItemId is not null)
            .Select(allergy => allergy.AllergenItemId!.Value)
            .Distinct()
            .ToList();

        if (allergenItemIds.Count == 0)
            return;

        var therapeuticClassId = await TherapeuticClassOf(dbContext, proposal.MedicationDefinitionId, cancellationToken);

        var rules = await dbContext.AllergyCrossReactivityRules.AsNoTracking()
            .Where(rule => rule.IsActive && allergenItemIds.Contains(rule.AllergenItemId))
            .ToListAsync(cancellationToken);

        foreach (var rule in rules)
        {
            var applies =
                (rule.MedicationDefinitionId is not null && rule.MedicationDefinitionId == proposal.MedicationDefinitionId)
                || (rule.TherapeuticClassItemId is not null && therapeuticClassId is not null
                    && rule.TherapeuticClassItemId == therapeuticClassId);

            if (!applies)
                continue;

            findings.Add(new PreflightFindingDto(
                nameof(ClinicalAlertType.AllergyCrossReactivity),
                rule.Severity.ToString(),
                $"'{proposal.MedicationName}' may cross-react with the patient's recorded allergy to '{rule.AllergenLabel}' ({rule.MedicationLabel}).",
                $"{rule.Note ?? "Confirm with pharmacy before prescribing."} Rule source: {rule.Source}."));
        }
    }

    private static void EvaluateDuplicateOrder(
        List<PreflightFindingDto> findings, PrescriptionProposal proposal, List<MedicationOrder> otherActiveOrders)
    {
        var duplicate = otherActiveOrders.FirstOrDefault(other =>
            string.Equals(other.MedicationName, proposal.MedicationName, StringComparison.OrdinalIgnoreCase));

        if (duplicate is null)
            return;

        findings.Add(new PreflightFindingDto(
            nameof(ClinicalAlertType.DuplicateOrder),
            nameof(ClinicalAlertSeverity.Warning),
            $"The patient already has another active order for '{proposal.MedicationName}' ({duplicate.Dose} {duplicate.Frequency}).",
            "Confirm this is not an unintentional duplicate prescription."));
    }

    private static async Task EvaluateDuplicateTherapeuticClass(
        List<PreflightFindingDto> findings,
        IApplicationDbContext dbContext,
        PrescriptionProposal proposal,
        List<MedicationOrder> otherActiveOrders,
        CancellationToken cancellationToken)
    {
        var therapeuticClassId = await TherapeuticClassOf(dbContext, proposal.MedicationDefinitionId, cancellationToken);

        if (therapeuticClassId is null)
            return;

        var otherDefinitionIds = otherActiveOrders
            .Where(other => other.MedicationDefinitionId is not null && other.MedicationDefinitionId != proposal.MedicationDefinitionId)
            .Select(other => other.MedicationDefinitionId!.Value)
            .Distinct()
            .ToList();

        if (otherDefinitionIds.Count == 0)
            return;

        var sameClass = await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(definition => otherDefinitionIds.Contains(definition.Id) && definition.TherapeuticClassItemId == therapeuticClassId)
            .Select(definition => new { definition.NameEn, definition.TherapeuticClass })
            .ToListAsync(cancellationToken);

        if (sameClass.Count == 0)
            return;

        var names = string.Join(", ", sameClass.Select(definition => definition.NameEn));

        findings.Add(new PreflightFindingDto(
            nameof(ClinicalAlertType.DuplicateTherapeuticClass),
            nameof(ClinicalAlertSeverity.Warning),
            $"'{proposal.MedicationName}' is in the same therapeutic class ({sameClass[0].TherapeuticClass}) as an active order for {names}.",
            "Two drugs from one class are sometimes intended and sometimes an oversight. Confirm the intent."));
    }

    private static async Task EvaluateInteractions(
        List<PreflightFindingDto> findings,
        IApplicationDbContext dbContext,
        PrescriptionProposal proposal,
        List<MedicationOrder> otherActiveOrders,
        CancellationToken cancellationToken)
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
            .Concat(proposal.MedicationDefinitionId is { } id ? [id] : Array.Empty<Guid>())
            .Distinct()
            .ToList();

        var classByDefinition = await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(definition => definitionIds.Contains(definition.Id))
            .Select(definition => new { definition.Id, definition.TherapeuticClassItemId })
            .ToDictionaryAsync(definition => definition.Id, definition => definition.TherapeuticClassItemId, cancellationToken);

        var proposedClass = proposal.MedicationDefinitionId is { } proposalDefinition
            && classByDefinition.TryGetValue(proposalDefinition, out var value) ? value : null;
        var proposed = (proposal.MedicationDefinitionId, ClassId: proposedClass);

        foreach (var other in otherActiveOrders)
        {
            var otherClass = other.MedicationDefinitionId is { } otherDefinition
                && classByDefinition.TryGetValue(otherDefinition, out var otherValue) ? otherValue : null;
            var otherIdentity = (other.MedicationDefinitionId, ClassId: otherClass);

            var rule = rules.FirstOrDefault(candidate =>
                Side(candidate.LeftMedicationDefinitionId, candidate.LeftTherapeuticClassItemId, proposed)
                && Side(candidate.RightMedicationDefinitionId, candidate.RightTherapeuticClassItemId, otherIdentity)
                || Side(candidate.LeftMedicationDefinitionId, candidate.LeftTherapeuticClassItemId, otherIdentity)
                && Side(candidate.RightMedicationDefinitionId, candidate.RightTherapeuticClassItemId, proposed));

            if (rule is null)
                continue;

            findings.Add(new PreflightFindingDto(
                nameof(ClinicalAlertType.DrugInteraction),
                rule.Severity.ToString(),
                $"'{proposal.MedicationName}' interacts with the patient's active '{other.MedicationName}': {rule.Effect}",
                $"{rule.Management ?? "Review the combination before prescribing."} Rule source: {rule.Source}."));
        }
    }

    private static async Task EvaluateDoseRange(
        List<PreflightFindingDto> findings,
        IApplicationDbContext dbContext,
        PrescriptionProposal proposal,
        CancellationToken cancellationToken)
    {
        if (proposal.MedicationDefinitionId is not { } definitionId || proposal.DoseValue is not { } doseValue)
            return;

        var rules = await dbContext.MedicationDoseRules.AsNoTracking()
            .Where(rule => rule.IsActive && rule.MedicationDefinitionId == definitionId)
            .ToListAsync(cancellationToken);

        if (rules.Count == 0)
            return;

        var patient = await dbContext.Patients.AsNoTracking()
            .Where(candidate => candidate.Id == proposal.PatientId)
            .Select(candidate => new { candidate.DateOfBirth })
            .FirstOrDefaultAsync(cancellationToken);

        int? ageYears = patient is null ? null : AgeInYears(patient.DateOfBirth);
        var weightKg = await LatestWeightKg(dbContext, proposal.PatientId, cancellationToken);

        // A rule scoped to a route can only judge a proposal that names one.
        var route = proposal.Route;

        foreach (var rule in rules.Where(rule => route is { } r ? rule.AppliesTo(r, ageYears) : rule.Route is null && rule.AppliesTo(MedicationRoute.Other, ageYears)))
        {
            if (rule.DoseUnitItemId is not null && rule.DoseUnitItemId != proposal.DoseUnitItemId)
                continue;

            if (rule.Breach(doseValue, weightKg) is not { } breach)
                continue;

            findings.Add(new PreflightFindingDto(
                nameof(ClinicalAlertType.DoseOutOfRange),
                nameof(ClinicalAlertSeverity.Critical),
                $"'{proposal.MedicationName}' at {doseValue:0.##} {rule.DoseUnitLabel} is {breach}.",
                $"Check the dose before prescribing. Rule source: {rule.Source}."));
        }
    }

    /// <summary>
    /// The one check that reads <see cref="MedicationDefinition.IsHighAlert"/> -- previously a
    /// write-only field (set on the admin screen, shown in a table column, read by nothing).
    /// Structural: it names no interaction or dose limit, so it works even with the knowledge base
    /// empty (assessment finding 05).
    /// </summary>
    private static async Task EvaluateHighAlert(
        List<PreflightFindingDto> findings,
        IApplicationDbContext dbContext,
        PrescriptionProposal proposal,
        CancellationToken cancellationToken)
    {
        if (proposal.MedicationDefinitionId is not { } definitionId)
            return;

        var isHighAlert = await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(definition => definition.Id == definitionId)
            .Select(definition => definition.IsHighAlert)
            .FirstOrDefaultAsync(cancellationToken);

        if (!isHighAlert)
            return;

        findings.Add(new PreflightFindingDto(
            nameof(ClinicalAlertType.HighAlertMedication),
            nameof(ClinicalAlertSeverity.Warning),
            $"'{proposal.MedicationName}' is a high-alert medication -- an error carries a higher risk of serious patient harm.",
            "Follow the hospital's high-alert medication protocol (independent double-check, standard concentration, clear labeling) before administration."));
    }

    private static async Task<Guid?> TherapeuticClassOf(
        IApplicationDbContext dbContext, Guid? medicationDefinitionId, CancellationToken cancellationToken)
    {
        if (medicationDefinitionId is not { } id)
            return null;

        return await dbContext.MedicationDefinitions.AsNoTracking()
            .Where(definition => definition.Id == id)
            .Select(definition => definition.TherapeuticClassItemId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static async Task<decimal?> LatestWeightKg(
        IApplicationDbContext dbContext, Guid patientId, CancellationToken cancellationToken)
    {
        // Materialised before ordering: the SQLite test provider cannot translate ORDER BY over a
        // DateTimeOffset column.
        var weights = await dbContext.VitalSigns.AsNoTracking()
            .Where(vitals => vitals.PatientId == patientId && vitals.WeightKg != null && vitals.EnteredInErrorAt == null)
            .Select(vitals => new { vitals.RecordedAt, vitals.WeightKg })
            .ToListAsync(cancellationToken);

        return weights.OrderByDescending(entry => entry.RecordedAt).FirstOrDefault()?.WeightKg;
    }

    private static bool Side(Guid? ruleDefinitionId, Guid? ruleClassId, (Guid? MedicationDefinitionId, Guid? ClassId) identity) =>
        (ruleDefinitionId is not null && ruleDefinitionId == identity.MedicationDefinitionId)
        || (ruleClassId is not null && identity.ClassId is not null && ruleClassId == identity.ClassId);

    private static int AgeInYears(DateOnly dateOfBirth)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dateOfBirth.Year;

        return dateOfBirth > today.AddYears(-age) ? age - 1 : age;
    }
}
