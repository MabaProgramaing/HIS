using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A master formula (spec §33). The formula is the stable identity — "our 1% hydrocortisone cream";
/// what it actually contains and how it is made lives in <see cref="CompoundingFormulaVersion"/>, so
/// changing a recipe never rewrites the one a past batch was made from.
/// </summary>
public sealed class CompoundingFormula : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public CompoundingType CompoundingType { get; private set; }

    /// <summary>
    /// The medication concept the preparation is, when the hospital catalogues it as a dispensable
    /// medication. Null for a preparation made only to order.
    /// </summary>
    public Guid? ProducedMedicationConceptId { get; private set; }

    /// <summary>Unit the yield is expressed in — an Inventory unit of measure, since the output is stockable.</summary>
    public Guid? YieldUnitOfMeasureId { get; private set; }

    public bool IsActive { get; private set; }

    private CompoundingFormula()
    {
    }

    public static CompoundingFormula Create(
        string code,
        string nameEn,
        CompoundingType compoundingType,
        string? nameAr = null,
        Guid? producedMedicationConceptId = null,
        Guid? yieldUnitOfMeasureId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        return new CompoundingFormula
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            CompoundingType = compoundingType,
            ProducedMedicationConceptId = producedMedicationConceptId,
            YieldUnitOfMeasureId = yieldUnitOfMeasureId,
            IsActive = true,
        };
    }

    public void Update(
        string nameEn,
        string? nameAr,
        CompoundingType compoundingType,
        Guid? producedMedicationConceptId,
        Guid? yieldUnitOfMeasureId)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        CompoundingType = compoundingType;
        ProducedMedicationConceptId = producedMedicationConceptId;
        YieldUnitOfMeasureId = yieldUnitOfMeasureId;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>True for the types that may only be made in a location licensed for them (spec §34, §35).</summary>
    public bool RequiresSterileFacility =>
        CompoundingType is CompoundingType.Sterile
            or CompoundingType.IvAdmixture
            or CompoundingType.Hazardous
            or CompoundingType.ParenteralNutrition;

    public bool IsHazardous => CompoundingType is CompoundingType.Hazardous;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
