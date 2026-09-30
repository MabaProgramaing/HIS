using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The pharmacy-owned clinical definition of a medication -- ingredient, strength, form, route and
/// the safety classifications that drive verification (spec §5.1). Distinct from
/// <see cref="MedicationProduct"/>, which is the purchasable pack, and from the EMR
/// <c>MedicationDefinition</c>, which is the prescribing vocabulary: <see cref="MedicationDefinitionId"/>
/// links the two so an EMR order resolves to exactly one pharmacy concept instead of being matched on
/// a name string (spec §15).
///
/// Every classification that could have been a free-text field is either a boolean, an enum, or a
/// reference into a controlled catalog (structured-data policy, spec §7).
/// </summary>
public sealed class MedicationConcept : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string GenericNameEn { get; private set; } = null!;

    public string? GenericNameAr { get; private set; }

    /// <summary>Label strength as displayed, e.g. "500 mg" or "250 mg/5 mL"; the structured breakdown lives in <see cref="Ingredients"/>.</summary>
    public string? StrengthDisplay { get; private set; }

    /// <summary>Dose form ("dose-form" catalog): tablet, capsule, injection, cream.</summary>
    public Guid DoseFormItemId { get; private set; }

    /// <summary>Default administration route ("route" catalog); further permitted routes live in <see cref="Routes"/>.</summary>
    public Guid DefaultRouteItemId { get; private set; }

    /// <summary>Therapeutic class ("therapeutic-class" catalog, spec §5.1).</summary>
    public Guid? TherapeuticClassItemId { get; private set; }

    public Guid? TherapeuticSubclassItemId { get; private set; }

    /// <summary>Default dose unit for prescribing ("dose-unit" catalog).</summary>
    public Guid? DefaultDoseUnitItemId { get; private set; }

    /// <summary>Unit the pharmacy dispenses in -- an Inventory unit of measure, since dispensing draws on stock.</summary>
    public Guid? DispensingUnitOfMeasureId { get; private set; }

    public bool IsControlled { get; private set; }

    /// <summary>Local controlled schedule ("controlled-category" catalog); jurisdictions differ, so it is reference data rather than an enum (spec §22).</summary>
    public Guid? ControlledCategoryItemId { get; private set; }

    public bool IsHighAlert { get; private set; }

    /// <summary>Look-alike/sound-alike group ("lasa-group" catalog). Members of one group warn against each other during selection (spec §21).</summary>
    public Guid? LasaGroupItemId { get; private set; }

    public AntimicrobialRestrictionLevel AntimicrobialLevel { get; private set; }

    /// <summary>
    /// The oral form of the same agent (spec §23; HIS-089). What makes an intravenous-to-oral switch
    /// a question the system can ask rather than one a pharmacist has to remember: without this link
    /// nothing knows that intravenous levofloxacin and oral levofloxacin are the same treatment.
    /// </summary>
    public Guid? OralEquivalentConceptId { get; private set; }

    public bool IsHazardous { get; private set; }

    public bool RequiresRefrigeration { get; private set; }

    /// <summary>
    /// Special storage beyond the fridge (spec §37; HIS-080). Structured, because these belong on a
    /// label and a pick list, and a storage rule buried in a free-text note reaches neither.
    /// </summary>
    public bool RequiresLightProtection { get; private set; }

    /// <summary>Must be kept within a controlled ambient range -- not refrigerated, but not "room temperature, whatever that is" either.</summary>
    public bool RequiresControlledAmbient { get; private set; }

    /// <summary>How long this product tolerates being out of its storage on the way home; null means no stated limit.</summary>
    public int? MaxTransitMinutes { get; private set; }

    /// <summary>
    /// How lots of this medication are suggested at dispense (spec §10; HIS-073): FEFO unless a
    /// medication-specific policy says otherwise. Set on its own, not through Create/Update, because
    /// it is a governance decision made after the concept exists.
    /// </summary>
    public LotSelectionRule LotSelectionRule { get; private set; } = LotSelectionRule.Fefo;

    /// <summary>Special storage requirement beyond refrigeration ("storage-condition" catalog): light-protected, controlled ambient (spec §37).</summary>
    public Guid? StorageConditionItemId { get; private set; }

    public bool IsPediatricApplicable { get; private set; }

    public bool IsNeonatalApplicable { get; private set; }

    /// <summary>Institutionally governed pregnancy category ("pregnancy-category" catalog, spec §20).</summary>
    public Guid? PregnancyCategoryItemId { get; private set; }

    public bool RequiresRenalAdjustment { get; private set; }

    public bool RequiresHepaticAdjustment { get; private set; }

    /// <summary>Narrative dosing guidance shown during verification -- genuine clinical prose, not a classification.</summary>
    public string? DosingNotes { get; private set; }

    /// <summary>The EMR prescribing-catalog entry this concept fulfils, so an incoming order maps without name matching (spec §15).</summary>
    public Guid? MedicationDefinitionId { get; private set; }

    public string? StandardCode { get; private set; }

    public string? CodingSystem { get; private set; }

    public DateOnly? EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public bool IsActive { get; private set; }

    private readonly List<MedicationConceptIngredient> _ingredients = [];

    /// <summary>
    /// Read-side navigation only. The child rows are written by the application layer against their
    /// own sets (delete-then-insert with a save between), because severing them through this
    /// collection would orphan rows that the soft-delete interceptor cannot resolve.
    /// </summary>
    public IReadOnlyCollection<MedicationConceptIngredient> Ingredients => _ingredients.AsReadOnly();

    private readonly List<MedicationConceptRoute> _routes = [];

    /// <summary>Routes this concept may be given by, beyond <see cref="DefaultRouteItemId"/> (spec §5.1). Read-side navigation only.</summary>
    public IReadOnlyCollection<MedicationConceptRoute> Routes => _routes.AsReadOnly();

    private readonly List<MedicationSynonym> _synonyms = [];

    /// <summary>Read-side navigation only.</summary>
    public IReadOnlyCollection<MedicationSynonym> Synonyms => _synonyms.AsReadOnly();

    private MedicationConcept()
    {
    }

    public static MedicationConcept Create(
        string code,
        string genericNameEn,
        Guid doseFormItemId,
        Guid defaultRouteItemId,
        string? genericNameAr = null,
        string? strengthDisplay = null,
        Guid? therapeuticClassItemId = null,
        Guid? therapeuticSubclassItemId = null,
        Guid? defaultDoseUnitItemId = null,
        Guid? dispensingUnitOfMeasureId = null,
        bool isControlled = false,
        Guid? controlledCategoryItemId = null,
        bool isHighAlert = false,
        Guid? lasaGroupItemId = null,
        AntimicrobialRestrictionLevel antimicrobialLevel = AntimicrobialRestrictionLevel.NotAntimicrobial,
        bool isHazardous = false,
        bool requiresRefrigeration = false,
        Guid? storageConditionItemId = null,
        bool isPediatricApplicable = true,
        bool isNeonatalApplicable = false,
        Guid? pregnancyCategoryItemId = null,
        bool requiresRenalAdjustment = false,
        bool requiresHepaticAdjustment = false,
        string? dosingNotes = null,
        Guid? medicationDefinitionId = null,
        string? standardCode = null,
        string? codingSystem = null,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        var concept = new MedicationConcept
        {
            Code = code.Trim().ToUpperInvariant(),
            IsActive = true,
        };

        concept.Apply(
            genericNameEn, genericNameAr, doseFormItemId, defaultRouteItemId, strengthDisplay,
            therapeuticClassItemId, therapeuticSubclassItemId, defaultDoseUnitItemId, dispensingUnitOfMeasureId,
            isControlled, controlledCategoryItemId, isHighAlert, lasaGroupItemId, antimicrobialLevel,
            isHazardous, requiresRefrigeration, storageConditionItemId, isPediatricApplicable,
            isNeonatalApplicable, pregnancyCategoryItemId, requiresRenalAdjustment, requiresHepaticAdjustment,
            dosingNotes, medicationDefinitionId, standardCode, codingSystem, effectiveFrom, effectiveTo);

        return concept;
    }

    public void Update(
        string genericNameEn,
        string? genericNameAr,
        Guid doseFormItemId,
        Guid defaultRouteItemId,
        string? strengthDisplay,
        Guid? therapeuticClassItemId,
        Guid? therapeuticSubclassItemId,
        Guid? defaultDoseUnitItemId,
        Guid? dispensingUnitOfMeasureId,
        bool isControlled,
        Guid? controlledCategoryItemId,
        bool isHighAlert,
        Guid? lasaGroupItemId,
        AntimicrobialRestrictionLevel antimicrobialLevel,
        bool isHazardous,
        bool requiresRefrigeration,
        Guid? storageConditionItemId,
        bool isPediatricApplicable,
        bool isNeonatalApplicable,
        Guid? pregnancyCategoryItemId,
        bool requiresRenalAdjustment,
        bool requiresHepaticAdjustment,
        string? dosingNotes,
        Guid? medicationDefinitionId,
        string? standardCode,
        string? codingSystem,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo) =>
        Apply(
            genericNameEn, genericNameAr, doseFormItemId, defaultRouteItemId, strengthDisplay,
            therapeuticClassItemId, therapeuticSubclassItemId, defaultDoseUnitItemId, dispensingUnitOfMeasureId,
            isControlled, controlledCategoryItemId, isHighAlert, lasaGroupItemId, antimicrobialLevel,
            isHazardous, requiresRefrigeration, storageConditionItemId, isPediatricApplicable,
            isNeonatalApplicable, pregnancyCategoryItemId, requiresRenalAdjustment, requiresHepaticAdjustment,
            dosingNotes, medicationDefinitionId, standardCode, codingSystem, effectiveFrom, effectiveTo);

    public void LinkToPrescribingCatalog(Guid medicationDefinitionId) => MedicationDefinitionId = medicationDefinitionId;

    /// <summary>Links this concept to the oral form of the same agent, or clears the link (HIS-089).</summary>
    public void LinkOralEquivalent(Guid? oralEquivalentConceptId)
    {
        if (oralEquivalentConceptId == Id)
            throw new ArgumentException("A medicine cannot be its own oral equivalent.", nameof(oralEquivalentConceptId));

        OralEquivalentConceptId = oralEquivalentConceptId;
    }

    /// <summary>
    /// The storage rules that travel with the medicine rather than with a batch (HIS-080): light
    /// protection, a controlled ambient range, and how long it may be out of storage in transit.
    /// </summary>
    public void SetStorageRules(bool requiresLightProtection, bool requiresControlledAmbient, int? maxTransitMinutes)
    {
        if (maxTransitMinutes is { } minutes and (< 1 or > 1440))
            throw new ArgumentOutOfRangeException(nameof(maxTransitMinutes), "The transit allowance is between 1 and 1440 minutes.");

        RequiresLightProtection = requiresLightProtection;
        RequiresControlledAmbient = requiresControlledAmbient;
        MaxTransitMinutes = maxTransitMinutes;
    }

    public void SetLotSelectionRule(LotSelectionRule rule)
    {
        if (!Enum.IsDefined(rule))
            throw new ArgumentException("Unknown lot selection rule.", nameof(rule));

        LotSelectionRule = rule;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>
    /// Whether the concept may be selected on <paramref name="onDate"/>. Inactive or out-of-window
    /// concepts stay readable for historical records but are excluded from new selection (spec §7).
    /// </summary>
    public bool IsSelectableOn(DateOnly onDate) =>
        IsActive
        && (EffectiveFrom is not { } from || onDate >= from)
        && (EffectiveTo is not { } to || onDate <= to);

    private void Apply(
        string genericNameEn, string? genericNameAr, Guid doseFormItemId, Guid defaultRouteItemId,
        string? strengthDisplay, Guid? therapeuticClassItemId, Guid? therapeuticSubclassItemId,
        Guid? defaultDoseUnitItemId, Guid? dispensingUnitOfMeasureId, bool isControlled,
        Guid? controlledCategoryItemId, bool isHighAlert, Guid? lasaGroupItemId,
        AntimicrobialRestrictionLevel antimicrobialLevel, bool isHazardous, bool requiresRefrigeration,
        Guid? storageConditionItemId, bool isPediatricApplicable, bool isNeonatalApplicable,
        Guid? pregnancyCategoryItemId, bool requiresRenalAdjustment, bool requiresHepaticAdjustment,
        string? dosingNotes, Guid? medicationDefinitionId, string? standardCode, string? codingSystem,
        DateOnly? effectiveFrom, DateOnly? effectiveTo)
    {
        if (string.IsNullOrWhiteSpace(genericNameEn))
            throw new ArgumentException("Generic name is required.", nameof(genericNameEn));

        if (doseFormItemId == Guid.Empty)
            throw new ArgumentException("A dose form is required.", nameof(doseFormItemId));

        if (defaultRouteItemId == Guid.Empty)
            throw new ArgumentException("A default route is required.", nameof(defaultRouteItemId));

        if (effectiveFrom is { } from && effectiveTo is { } to && to < from)
            throw new ArgumentException("The effective-to date cannot precede the effective-from date.", nameof(effectiveTo));

        // A controlled medication without a schedule cannot be handled correctly by the register or
        // the authorized-location gate, so the pair is enforced here rather than left to a screen (spec §22).
        if (isControlled && controlledCategoryItemId is null)
            throw new ArgumentException("A controlled medication requires a controlled category.", nameof(controlledCategoryItemId));

        GenericNameEn = genericNameEn.Trim();
        GenericNameAr = Trimmed(genericNameAr);
        DoseFormItemId = doseFormItemId;
        DefaultRouteItemId = defaultRouteItemId;
        StrengthDisplay = Trimmed(strengthDisplay);
        TherapeuticClassItemId = therapeuticClassItemId;
        TherapeuticSubclassItemId = therapeuticSubclassItemId;
        DefaultDoseUnitItemId = defaultDoseUnitItemId;
        DispensingUnitOfMeasureId = dispensingUnitOfMeasureId;
        IsControlled = isControlled;
        ControlledCategoryItemId = isControlled ? controlledCategoryItemId : null;
        IsHighAlert = isHighAlert;
        LasaGroupItemId = lasaGroupItemId;
        AntimicrobialLevel = antimicrobialLevel;
        IsHazardous = isHazardous;
        RequiresRefrigeration = requiresRefrigeration;
        StorageConditionItemId = storageConditionItemId;
        IsPediatricApplicable = isPediatricApplicable;
        IsNeonatalApplicable = isNeonatalApplicable;
        PregnancyCategoryItemId = pregnancyCategoryItemId;
        RequiresRenalAdjustment = requiresRenalAdjustment;
        RequiresHepaticAdjustment = requiresHepaticAdjustment;
        DosingNotes = Trimmed(dosingNotes);
        MedicationDefinitionId = medicationDefinitionId;
        StandardCode = Trimmed(standardCode);
        CodingSystem = Trimmed(codingSystem);
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
