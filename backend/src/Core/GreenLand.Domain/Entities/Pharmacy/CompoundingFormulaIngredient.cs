using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One ingredient a formula version calls for (spec §33). Names a medication concept rather than a
/// specific product: the recipe says what goes in, the preparation records which brand and lot
/// actually did.
/// </summary>
public sealed class CompoundingFormulaIngredient : AuditableEntity
{
    public Guid CompoundingFormulaVersionId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>Inventory unit of measure -- the ingredient is consumed from stock.</summary>
    public Guid? UnitOfMeasureId { get; private set; }

    /// <summary>
    /// The vehicle a sterile admixture is made up in (spec §34). Exactly one base per version is
    /// enforced by the application layer, which sees them all at once.
    /// </summary>
    public bool IsBaseSolution { get; private set; }

    public int DisplayOrder { get; private set; }

    public string? Notes { get; private set; }

    private CompoundingFormulaIngredient()
    {
    }

    public static CompoundingFormulaIngredient Create(
        Guid compoundingFormulaVersionId,
        Guid medicationConceptId,
        decimal quantity,
        Guid? unitOfMeasureId = null,
        bool isBaseSolution = false,
        int displayOrder = 0,
        string? notes = null)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("An ingredient medication is required.", nameof(medicationConceptId));

        if (quantity <= 0)
            throw new ArgumentException("Ingredient quantity must be greater than zero.", nameof(quantity));

        return new CompoundingFormulaIngredient
        {
            CompoundingFormulaVersionId = compoundingFormulaVersionId,
            MedicationConceptId = medicationConceptId,
            Quantity = quantity,
            UnitOfMeasureId = unitOfMeasureId,
            IsBaseSolution = isBaseSolution,
            DisplayOrder = displayOrder,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>Scales the recipe quantity for a batch of a different size than the expected yield.</summary>
    public decimal QuantityFor(decimal expectedYield, decimal batchSize) =>
        expectedYield <= 0 ? Quantity : Quantity * batchSize / expectedYield;
}
