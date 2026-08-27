using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Laboratory test catalog record (spec §12 of the policy, spec §33): lab orders select from this
/// catalog and reference it by id — test names are never free-typed. Reference ranges here are
/// display defaults; authoritative result interpretation stays with the laboratory.
/// </summary>
public sealed class LabTestDefinition : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>Panel/category, e.g. Hematology, Chemistry, Microbiology.</summary>
    public string? Category { get; private set; }

    /// <summary>Specimen type, e.g. Blood, Urine, CSF.</summary>
    public string? SpecimenType { get; private set; }

    public string? DefaultUnitCode { get; private set; }

    public string? ReferenceRangeLow { get; private set; }

    public string? ReferenceRangeHigh { get; private set; }

    public string? SynonymsCsv { get; private set; }

    public string? StandardCode { get; private set; }

    public string? CodingSystem { get; private set; }

    public bool IsActive { get; private set; }

    public int DisplayOrder { get; private set; }

    private LabTestDefinition()
    {
    }

    public static LabTestDefinition Create(
        string code,
        string nameEn,
        string? nameAr = null,
        string? category = null,
        string? specimenType = null,
        string? defaultUnitCode = null,
        string? referenceRangeLow = null,
        string? referenceRangeHigh = null,
        string? synonymsCsv = null,
        string? standardCode = null,
        string? codingSystem = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        return new LabTestDefinition
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            Category = Trimmed(category),
            SpecimenType = Trimmed(specimenType),
            DefaultUnitCode = Trimmed(defaultUnitCode),
            ReferenceRangeLow = Trimmed(referenceRangeLow),
            ReferenceRangeHigh = Trimmed(referenceRangeHigh),
            SynonymsCsv = Trimmed(synonymsCsv),
            StandardCode = Trimmed(standardCode),
            CodingSystem = Trimmed(codingSystem),
            IsActive = true,
        };
    }

    public void Update(
        string nameEn, string? nameAr, string? category, string? specimenType,
        string? defaultUnitCode, string? referenceRangeLow, string? referenceRangeHigh,
        string? synonymsCsv, string? standardCode, string? codingSystem, int displayOrder)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        Category = Trimmed(category);
        SpecimenType = Trimmed(specimenType);
        DefaultUnitCode = Trimmed(defaultUnitCode);
        ReferenceRangeLow = Trimmed(referenceRangeLow);
        ReferenceRangeHigh = Trimmed(referenceRangeHigh);
        SynonymsCsv = Trimmed(synonymsCsv);
        StandardCode = Trimmed(standardCode);
        CodingSystem = Trimmed(codingSystem);
        DisplayOrder = displayOrder;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
