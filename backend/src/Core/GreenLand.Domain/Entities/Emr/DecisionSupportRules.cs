using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

// The clinical decision-support knowledge base (spec §61, §62).
//
// The two original rules matched drug names as text, which catches "Penicillin" prescribed to a
// penicillin-allergic patient and nothing else. Real checking needs knowledge -- which drugs
// interact, which allergies cross-react with which drugs, what a safe dose is -- and that knowledge
// is not something this system may invent. So it is modelled as reference data the hospital's own
// pharmacy owns: every rule carries the source it came from and who is accountable for it, and the
// engine evaluates whatever has been entered. An empty knowledge base produces no alerts, which is
// the honest behaviour -- and the alerts screen says so, so silence is never read as safety.

/// <summary>A rule pairs either two specific medications or two therapeutic classes.</summary>
public sealed class DrugInteractionRule : AuditableEntity
{
    public Guid? LeftMedicationDefinitionId { get; private set; }

    public Guid? LeftTherapeuticClassItemId { get; private set; }

    public string LeftLabel { get; private set; } = null!;

    public Guid? RightMedicationDefinitionId { get; private set; }

    public Guid? RightTherapeuticClassItemId { get; private set; }

    public string RightLabel { get; private set; } = null!;

    public ClinicalAlertSeverity Severity { get; private set; }

    /// <summary>What happens clinically when the two are combined.</summary>
    public string Effect { get; private set; } = null!;

    /// <summary>What the prescriber should do about it.</summary>
    public string? Management { get; private set; }

    /// <summary>Where this rule came from -- a formulary, a monograph, a pharmacy decision. Required: an unsourced rule is an opinion.</summary>
    public string Source { get; private set; } = null!;

    public bool IsActive { get; private set; }

    /// <summary>The import batch that loaded this rule; null for rules entered by hand.</summary>
    public Guid? ImportBatchId { get; private set; }

    private DrugInteractionRule()
    {
    }

    public void AttachToBatch(Guid importBatchId) => ImportBatchId = importBatchId;

    public static DrugInteractionRule Create(
        string leftLabel,
        string rightLabel,
        ClinicalAlertSeverity severity,
        string effect,
        string source,
        Guid? leftMedicationDefinitionId = null,
        Guid? leftTherapeuticClassItemId = null,
        Guid? rightMedicationDefinitionId = null,
        Guid? rightTherapeuticClassItemId = null,
        string? management = null)
    {
        if (leftMedicationDefinitionId is null && leftTherapeuticClassItemId is null)
            throw new ArgumentException("One side of the interaction must name a medication or a therapeutic class.", nameof(leftMedicationDefinitionId));

        if (rightMedicationDefinitionId is null && rightTherapeuticClassItemId is null)
            throw new ArgumentException("The other side of the interaction must name a medication or a therapeutic class.", nameof(rightMedicationDefinitionId));

        if (string.IsNullOrWhiteSpace(effect))
            throw new ArgumentException("The clinical effect of the interaction is required.", nameof(effect));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("A rule must record where it came from.", nameof(source));

        return new DrugInteractionRule
        {
            LeftMedicationDefinitionId = leftMedicationDefinitionId,
            LeftTherapeuticClassItemId = leftTherapeuticClassItemId,
            LeftLabel = leftLabel.Trim(),
            RightMedicationDefinitionId = rightMedicationDefinitionId,
            RightTherapeuticClassItemId = rightTherapeuticClassItemId,
            RightLabel = rightLabel.Trim(),
            Severity = severity,
            Effect = effect.Trim(),
            Management = string.IsNullOrWhiteSpace(management) ? null : management.Trim(),
            Source = source.Trim(),
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

/// <summary>
/// What a recorded allergy means for prescribing: a penicillin allergy is a reason to question a
/// cephalosporin, and only a pharmacist can say which pairs matter here.
/// </summary>
public sealed class AllergyCrossReactivityRule : AuditableEntity
{
    /// <summary>The recorded allergen ("allergen" catalog, policy §16).</summary>
    public Guid AllergenItemId { get; private set; }

    public string AllergenLabel { get; private set; } = null!;

    public Guid? MedicationDefinitionId { get; private set; }

    public Guid? TherapeuticClassItemId { get; private set; }

    public string MedicationLabel { get; private set; } = null!;

    public ClinicalAlertSeverity Severity { get; private set; }

    public string? Note { get; private set; }

    public string Source { get; private set; } = null!;

    public bool IsActive { get; private set; }

    /// <summary>The import batch that loaded this rule; null for rules entered by hand.</summary>
    public Guid? ImportBatchId { get; private set; }

    private AllergyCrossReactivityRule()
    {
    }

    public void AttachToBatch(Guid importBatchId) => ImportBatchId = importBatchId;

    public static AllergyCrossReactivityRule Create(
        Guid allergenItemId,
        string allergenLabel,
        string medicationLabel,
        ClinicalAlertSeverity severity,
        string source,
        Guid? medicationDefinitionId = null,
        Guid? therapeuticClassItemId = null,
        string? note = null)
    {
        if (allergenItemId == Guid.Empty)
            throw new ArgumentException("The allergen is required.", nameof(allergenItemId));

        if (medicationDefinitionId is null && therapeuticClassItemId is null)
            throw new ArgumentException("The rule must name a medication or a therapeutic class.", nameof(medicationDefinitionId));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("A rule must record where it came from.", nameof(source));

        return new AllergyCrossReactivityRule
        {
            AllergenItemId = allergenItemId,
            AllergenLabel = allergenLabel.Trim(),
            MedicationDefinitionId = medicationDefinitionId,
            TherapeuticClassItemId = therapeuticClassItemId,
            MedicationLabel = medicationLabel.Trim(),
            Severity = severity,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            Source = source.Trim(),
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

/// <summary>
/// A safe single dose for one medication, optionally narrowed by route and by age band so a
/// paediatric range does not fire against an adult. Weight-based limits are what make this useful
/// on a children's ward, where the dose is only meaningful per kilogram.
/// </summary>
public sealed class MedicationDoseRule : AuditableEntity
{
    public Guid MedicationDefinitionId { get; private set; }

    public string MedicationLabel { get; private set; } = null!;

    /// <summary>Null means the rule applies to every route.</summary>
    public MedicationRoute? Route { get; private set; }

    public int? MinAgeYears { get; private set; }

    public int? MaxAgeYears { get; private set; }

    public decimal? MinSingleDose { get; private set; }

    public decimal? MaxSingleDose { get; private set; }

    /// <summary>Milligrams (or the rule's unit) per kilogram of body weight for a single dose.</summary>
    public decimal? MaxSingleDosePerKg { get; private set; }

    /// <summary>
    /// The day's total per kilogram (HIS-088). Separate from the single-dose limit because a dose can
    /// be reasonable on its own and wrong four times a day, and a rule that knows only one of the two
    /// cannot see the difference.
    /// </summary>
    public decimal? MaxDosePerKgPerDay { get; private set; }

    /// <summary>
    /// Per square metre of body surface area (HIS-088) -- how cytotoxics and many paediatric regimens
    /// are actually written. Held beside the per-kilogram limit rather than converted into it: the two
    /// scale differently with size, which is the reason BSA dosing exists at all.
    /// </summary>
    public decimal? MaxSingleDosePerBsa { get; private set; }

    /// <summary>Dose unit ("dose-unit" catalog, policy §16); the rule only applies to orders written in the same unit.</summary>
    public Guid? DoseUnitItemId { get; private set; }

    public string DoseUnitLabel { get; private set; } = null!;

    public string Source { get; private set; } = null!;

    public bool IsActive { get; private set; }

    /// <summary>The import batch that loaded this rule; null for rules entered by hand.</summary>
    public Guid? ImportBatchId { get; private set; }

    private MedicationDoseRule()
    {
    }

    public void AttachToBatch(Guid importBatchId) => ImportBatchId = importBatchId;

    /// <summary>
    /// Adds the limits the pharmacy dose calculator checks against (HIS-088). Set separately from
    /// <see cref="Create"/> so the existing rule -- that a dose rule must set at least one limit --
    /// keeps its meaning: these narrow a rule that already exists, they do not make one out of nothing.
    /// </summary>
    public void SetPaediatricLimits(decimal? maxDosePerKgPerDay, decimal? maxSingleDosePerBsa)
    {
        if (maxDosePerKgPerDay is <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxDosePerKgPerDay), "A daily limit must be positive.");

        if (maxSingleDosePerBsa is <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxSingleDosePerBsa), "A body-surface-area limit must be positive.");

        MaxDosePerKgPerDay = maxDosePerKgPerDay;
        MaxSingleDosePerBsa = maxSingleDosePerBsa;
    }

    public static MedicationDoseRule Create(
        Guid medicationDefinitionId,
        string medicationLabel,
        string doseUnitLabel,
        string source,
        Guid? doseUnitItemId = null,
        MedicationRoute? route = null,
        int? minAgeYears = null,
        int? maxAgeYears = null,
        decimal? minSingleDose = null,
        decimal? maxSingleDose = null,
        decimal? maxSingleDosePerKg = null)
    {
        if (medicationDefinitionId == Guid.Empty)
            throw new ArgumentException("The medication is required.", nameof(medicationDefinitionId));

        if (minSingleDose is null && maxSingleDose is null && maxSingleDosePerKg is null)
            throw new ArgumentException("A dose rule must set at least one limit.", nameof(maxSingleDose));

        if (minSingleDose is not null && maxSingleDose is not null && minSingleDose > maxSingleDose)
            throw new ArgumentException("The minimum dose cannot exceed the maximum.", nameof(minSingleDose));

        if (minAgeYears is not null && maxAgeYears is not null && minAgeYears > maxAgeYears)
            throw new ArgumentException("The minimum age cannot exceed the maximum.", nameof(minAgeYears));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("A rule must record where it came from.", nameof(source));

        return new MedicationDoseRule
        {
            MedicationDefinitionId = medicationDefinitionId,
            MedicationLabel = medicationLabel.Trim(),
            Route = route,
            MinAgeYears = minAgeYears,
            MaxAgeYears = maxAgeYears,
            MinSingleDose = minSingleDose,
            MaxSingleDose = maxSingleDose,
            MaxSingleDosePerKg = maxSingleDosePerKg,
            DoseUnitItemId = doseUnitItemId,
            DoseUnitLabel = doseUnitLabel.Trim(),
            Source = source.Trim(),
            IsActive = true,
        };
    }

    public bool AppliesTo(MedicationRoute route, int? ageYears)
    {
        if (Route is not null && Route != route)
            return false;

        if (MinAgeYears is not null && (ageYears is null || ageYears < MinAgeYears))
            return false;

        if (MaxAgeYears is not null && (ageYears is null || ageYears > MaxAgeYears))
            return false;

        return true;
    }

    /// <summary>Returns the breach, or null when the dose is inside every limit this rule sets.</summary>
    public string? Breach(decimal doseValue, decimal? weightKg)
    {
        if (MinSingleDose is not null && doseValue < MinSingleDose)
            return $"below the minimum single dose of {MinSingleDose:0.##} {DoseUnitLabel}";

        if (MaxSingleDose is not null && doseValue > MaxSingleDose)
            return $"above the maximum single dose of {MaxSingleDose:0.##} {DoseUnitLabel}";

        if (MaxSingleDosePerKg is not null && weightKg is > 0)
        {
            var ceiling = MaxSingleDosePerKg.Value * weightKg.Value;

            if (doseValue > ceiling)
                return $"above the weight-based maximum of {MaxSingleDosePerKg:0.##} {DoseUnitLabel}/kg ({ceiling:0.##} {DoseUnitLabel} at {weightKg:0.##} kg)";
        }

        return null;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
