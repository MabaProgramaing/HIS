using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The vein a parenteral nutrition bag is destined for (spec §36).
///
/// <para>
/// This is the whole reason an osmolarity ceiling can exist. A 1,500 mOsm/L bag is routine down a
/// central line and causes thrombophlebitis in a peripheral one, so "is this osmolarity safe" is not
/// a question about the bag alone — and before this, nothing in the system recorded which vein was
/// meant.
/// </para>
/// </summary>
public enum NutritionAccessRoute
{
    Peripheral = 1,

    Central = 2,
}

/// <summary>
/// What part a component plays in a safety check (spec §36). Governed configuration says which
/// catalog entry is the calcium source and which is the phosphate, because the alternative is
/// matching on a name, and a hospital that calls it "calcium gluconate 10%" would silently stop
/// being checked.
/// </summary>
public enum NutritionComponentRole
{
    /// <summary>Contributes to the totals and to no safety check.</summary>
    Other = 1,

    Calcium = 2,

    Phosphate = 3,
}

/// <summary>Which hard limit a configured row expresses (spec §36).</summary>
public enum NutritionSafetyLimitType
{
    /// <summary>Maximum osmolarity in mOsm/L for the access route the limit is scoped to.</summary>
    Osmolarity = 1,

    /// <summary>
    /// Maximum calcium-phosphate product. Conventionally calcium in mEq/L multiplied by phosphate in
    /// mmol/L; above the configured ceiling the admixture is at risk of precipitating, which is a
    /// fatal embolism rather than a quality problem.
    /// </summary>
    CalciumPhosphateProduct = 2,
}

/// <summary>
/// A hard limit an admixture may not breach (spec §36).
///
/// <para>
/// Configured rather than coded, for the same reason <see cref="NutritionComponentProfile"/> is: the
/// numbers are clinical policy and differ between hospitals and between patient populations. What is
/// fixed here is that a breach <b>refuses the preparation and names the limit</b> — a computed number
/// nobody acts on is not a safety control.
/// </para>
/// </summary>
public sealed class NutritionSafetyLimit : AuditableEntity
{
    public NutritionSafetyLimitType LimitType { get; private set; }

    /// <summary>
    /// The route this limit applies to, or null for every route. An osmolarity ceiling is meaningless
    /// without one; a calcium-phosphate ceiling applies to any bag.
    /// </summary>
    public NutritionAccessRoute? AccessRoute { get; private set; }

    public decimal MaximumValue { get; private set; }

    /// <summary>Where the number comes from — a guideline, a manufacturer insert, a pharmacy decision.</summary>
    public string? Reference { get; private set; }

    public bool IsActive { get; private set; }

    private NutritionSafetyLimit()
    {
    }

    public static NutritionSafetyLimit Create(
        NutritionSafetyLimitType limitType,
        decimal maximumValue,
        NutritionAccessRoute? accessRoute = null,
        string? reference = null)
    {
        if (maximumValue <= 0)
            throw new ArgumentException("A limit must be greater than zero.", nameof(maximumValue));

        if (limitType is NutritionSafetyLimitType.Osmolarity && accessRoute is null)
        {
            throw new ArgumentException(
                "An osmolarity ceiling has to name the access route it applies to -- the same number is routine centrally and harmful peripherally.",
                nameof(accessRoute));
        }

        return new NutritionSafetyLimit
        {
            LimitType = limitType,
            AccessRoute = accessRoute,
            MaximumValue = maximumValue,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            IsActive = true,
        };
    }

    public void Update(decimal maximumValue, string? reference)
    {
        if (maximumValue <= 0)
            throw new ArgumentException("A limit must be greater than zero.", nameof(maximumValue));

        MaximumValue = maximumValue;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Whether this limit governs a bag going down <paramref name="route"/>.</summary>
    public bool AppliesTo(NutritionAccessRoute? route) => AccessRoute is null || AccessRoute == route;

    public bool IsBreachedBy(decimal value) => value > MaximumValue;
}

/// <summary>
/// One component's governed factors, exactly as they stood when a bag was made (spec §36).
///
/// <para>
/// <b>Why a snapshot rather than a version number.</b> A profile is edited in place, so "which
/// version was in force" has no answer to read back — and the question somebody actually asks about
/// a bag made last month is "what numbers produced these totals", which is this. The profile row is
/// referenced too, so a later reader can see both what was used and what it has become.
/// </para>
/// </summary>
public sealed class PreparationNutritionFactor : AuditableEntity
{
    public Guid CompoundedPreparationId { get; private set; }

    public Guid NutritionComponentItemId { get; private set; }

    /// <summary>Copied so the record reads without joining a catalog that may itself have moved on.</summary>
    public string ComponentName { get; private set; } = null!;

    public Guid UnitItemId { get; private set; }

    /// <summary>The profile these factors were read from, when it still exists.</summary>
    public Guid? NutritionComponentProfileId { get; private set; }

    public decimal Amount { get; private set; }

    public decimal? KilocaloriesPerUnit { get; private set; }

    public decimal? MilliosmolesPerUnit { get; private set; }

    public decimal? MillilitresPerUnit { get; private set; }

    public NutritionComponentRole Role { get; private set; }

    public decimal? PrecipitationFactorPerUnit { get; private set; }

    private PreparationNutritionFactor()
    {
    }

    public static PreparationNutritionFactor Create(
        Guid compoundedPreparationId,
        Guid nutritionComponentItemId,
        string componentName,
        Guid unitItemId,
        decimal amount,
        Guid? profileId,
        decimal? kilocaloriesPerUnit,
        decimal? milliosmolesPerUnit,
        decimal? millilitresPerUnit,
        NutritionComponentRole role,
        decimal? precipitationFactorPerUnit) =>
        new()
        {
            CompoundedPreparationId = compoundedPreparationId,
            NutritionComponentItemId = nutritionComponentItemId,
            ComponentName = componentName,
            UnitItemId = unitItemId,
            Amount = amount,
            NutritionComponentProfileId = profileId,
            KilocaloriesPerUnit = kilocaloriesPerUnit,
            MilliosmolesPerUnit = milliosmolesPerUnit,
            MillilitresPerUnit = millilitresPerUnit,
            Role = role,
            PrecipitationFactorPerUnit = precipitationFactorPerUnit,
        };
}
