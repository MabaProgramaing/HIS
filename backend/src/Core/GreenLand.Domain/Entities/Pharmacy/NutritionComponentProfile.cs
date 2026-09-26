using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The governed configuration a nutrition calculation is allowed to use (spec §36: "provide
/// calculation support only from clinically governed formulas/configuration").
///
/// One row per nutrition component: how many kilocalories and milliosmoles one unit of it contributes,
/// and how many millilitres of volume it adds. Nothing about a TPN bag is computed from a constant
/// baked into the code -- if a component has no active profile, the system says so rather than
/// guessing, because a guessed osmolarity is a clinical decision the system is not entitled to make.
/// </summary>
public sealed class NutritionComponentProfile : AuditableEntity
{
    /// <summary>The component this profile governs ("nutrition-component-type" catalog).</summary>
    public Guid NutritionComponentItemId { get; private set; }

    /// <summary>The unit the factors below are expressed per ("dose-unit" catalog).</summary>
    public Guid UnitItemId { get; private set; }

    public decimal? KilocaloriesPerUnit { get; private set; }

    public decimal? MilliosmolesPerUnit { get; private set; }

    /// <summary>Millilitres one unit contributes to the total volume, when the component carries volume.</summary>
    public decimal? MillilitresPerUnit { get; private set; }

    /// <summary>
    /// What part this component plays in a safety check (spec §36). Governed here rather than matched
    /// on a name, because a hospital that renames "calcium gluconate 10%" would otherwise silently
    /// stop being checked for precipitation.
    /// </summary>
    public NutritionComponentRole Role { get; private set; }

    /// <summary>
    /// What one unit contributes to the calcium-phosphate product: milliequivalents for a
    /// <see cref="NutritionComponentRole.Calcium"/> component, millimoles for a
    /// <see cref="NutritionComponentRole.Phosphate"/> one. Null for anything else, and null on a
    /// calcium or phosphate profile whose contribution has not been configured -- in which case the
    /// check reports that it could not be made rather than passing the bag.
    /// </summary>
    public decimal? PrecipitationFactorPerUnit { get; private set; }

    /// <summary>Where the factors come from -- a monograph, a manufacturer insert, a pharmacy decision.</summary>
    public string? Reference { get; private set; }

    public bool IsActive { get; private set; }

    private NutritionComponentProfile()
    {
    }

    public static NutritionComponentProfile Create(
        Guid nutritionComponentItemId,
        Guid unitItemId,
        decimal? kilocaloriesPerUnit = null,
        decimal? milliosmolesPerUnit = null,
        decimal? millilitresPerUnit = null,
        string? reference = null,
        NutritionComponentRole role = NutritionComponentRole.Other,
        decimal? precipitationFactorPerUnit = null)
    {
        if (nutritionComponentItemId == Guid.Empty)
            throw new ArgumentException("A nutrition component is required.", nameof(nutritionComponentItemId));

        if (unitItemId == Guid.Empty)
            throw new ArgumentException("A unit is required -- a factor without its unit is meaningless.", nameof(unitItemId));

        var profile = new NutritionComponentProfile
        {
            NutritionComponentItemId = nutritionComponentItemId,
            UnitItemId = unitItemId,
            IsActive = true,
        };

        profile.Update(
            kilocaloriesPerUnit, milliosmolesPerUnit, millilitresPerUnit, reference, role, precipitationFactorPerUnit);

        return profile;
    }

    public void Update(
        decimal? kilocaloriesPerUnit,
        decimal? milliosmolesPerUnit,
        decimal? millilitresPerUnit,
        string? reference,
        NutritionComponentRole role = NutritionComponentRole.Other,
        decimal? precipitationFactorPerUnit = null)
    {
        if (kilocaloriesPerUnit is < 0)
            throw new ArgumentException("Kilocalories per unit cannot be negative.", nameof(kilocaloriesPerUnit));

        if (milliosmolesPerUnit is < 0)
            throw new ArgumentException("Milliosmoles per unit cannot be negative.", nameof(milliosmolesPerUnit));

        if (millilitresPerUnit is < 0)
            throw new ArgumentException("Millilitres per unit cannot be negative.", nameof(millilitresPerUnit));

        // A profile that contributes nothing to any calculation is configuration that does not
        // configure anything.
        if (kilocaloriesPerUnit is null && milliosmolesPerUnit is null && millilitresPerUnit is null)
            throw new ArgumentException("A profile must supply at least one factor.", nameof(kilocaloriesPerUnit));

        if (precipitationFactorPerUnit is < 0)
            throw new ArgumentException("A precipitation factor cannot be negative.", nameof(precipitationFactorPerUnit));

        // A factor with no role has nothing to contribute to: it would be a number the check never
        // reads, which is worse than absent because it looks configured.
        if (precipitationFactorPerUnit is not null && role is NutritionComponentRole.Other)
        {
            throw new ArgumentException(
                "A precipitation factor belongs to a calcium or phosphate component; say which.",
                nameof(role));
        }

        KilocaloriesPerUnit = kilocaloriesPerUnit;
        MilliosmolesPerUnit = milliosmolesPerUnit;
        MillilitresPerUnit = millilitresPerUnit;
        Role = role;
        PrecipitationFactorPerUnit = precipitationFactorPerUnit;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
