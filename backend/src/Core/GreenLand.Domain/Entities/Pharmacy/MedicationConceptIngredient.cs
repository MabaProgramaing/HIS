using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One active or inactive ingredient of a <see cref="MedicationConcept"/> with its structured
/// strength (spec §5.1). The ingredient itself is a catalog reference rather than a typed name so
/// cross-reactivity and duplicate-therapy checks can compare identifiers (structured-data policy).
/// </summary>
public sealed class MedicationConceptIngredient : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    /// <summary>Ingredient ("medication-ingredient" catalog).</summary>
    public Guid IngredientItemId { get; private set; }

    public decimal? StrengthValue { get; private set; }

    /// <summary>Strength unit ("dose-unit" catalog); required whenever a strength value is given.</summary>
    public Guid? StrengthUnitItemId { get; private set; }

    /// <summary>False for excipients recorded for allergy screening rather than for potency.</summary>
    public bool IsActiveIngredient { get; private set; }

    private MedicationConceptIngredient()
    {
    }

    public static MedicationConceptIngredient Create(
        Guid medicationConceptId,
        Guid ingredientItemId,
        decimal? strengthValue = null,
        Guid? strengthUnitItemId = null,
        bool isActiveIngredient = true)
    {
        if (ingredientItemId == Guid.Empty)
            throw new ArgumentException("An ingredient is required.", nameof(ingredientItemId));

        if (strengthValue is { } value && value <= 0)
            throw new ArgumentException("Strength must be greater than zero.", nameof(strengthValue));

        if (strengthValue is not null && strengthUnitItemId is null)
            throw new ArgumentException("A strength value requires a strength unit.", nameof(strengthUnitItemId));

        return new MedicationConceptIngredient
        {
            MedicationConceptId = medicationConceptId,
            IngredientItemId = ingredientItemId,
            StrengthValue = strengthValue,
            StrengthUnitItemId = strengthUnitItemId,
            IsActiveIngredient = isActiveIngredient,
        };
    }
}
