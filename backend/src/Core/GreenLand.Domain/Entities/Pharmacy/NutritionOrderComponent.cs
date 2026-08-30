using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One structured component of a patient-specific nutrition order (spec §36).
///
/// The amount is this patient's, in a coded unit -- never a line of prose. The component type is
/// reference data, which is what lets the calculation reach a governed
/// <see cref="NutritionComponentProfile"/> instead of parsing a name.
/// </summary>
public sealed class NutritionOrderComponent : AuditableEntity
{
    public Guid CompoundingOrderId { get; private set; }

    /// <summary>What this is ("nutrition-component-type" catalog).</summary>
    public Guid NutritionComponentItemId { get; private set; }

    /// <summary>The product it is made from, when a specific one is chosen at order time.</summary>
    public Guid? MedicationProductId { get; private set; }

    public decimal Amount { get; private set; }

    /// <summary>The unit the amount is in ("dose-unit" catalog).</summary>
    public Guid UnitItemId { get; private set; }

    public int DisplayOrder { get; private set; }

    public string? Notes { get; private set; }

    private NutritionOrderComponent()
    {
    }

    public static NutritionOrderComponent Create(
        Guid compoundingOrderId,
        Guid nutritionComponentItemId,
        decimal amount,
        Guid unitItemId,
        Guid? medicationProductId = null,
        int displayOrder = 0,
        string? notes = null)
    {
        if (compoundingOrderId == Guid.Empty)
            throw new ArgumentException("A compounding order is required.", nameof(compoundingOrderId));

        if (nutritionComponentItemId == Guid.Empty)
            throw new ArgumentException("A component type is required.", nameof(nutritionComponentItemId));

        if (amount <= 0)
            throw new ArgumentException("Amount must be greater than zero.", nameof(amount));

        if (unitItemId == Guid.Empty)
            throw new ArgumentException("A unit is required -- an amount without its unit is not a dose.", nameof(unitItemId));

        return new NutritionOrderComponent
        {
            CompoundingOrderId = compoundingOrderId,
            NutritionComponentItemId = nutritionComponentItemId,
            MedicationProductId = medicationProductId,
            Amount = amount,
            UnitItemId = unitItemId,
            DisplayOrder = displayOrder,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }
}
