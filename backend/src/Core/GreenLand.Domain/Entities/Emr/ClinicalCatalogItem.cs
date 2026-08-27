using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One controlled value inside a generic clinical catalog, carrying the full structured-data
/// policy §32 shape plus hierarchy (§33), synonyms (§37) and an optional standard terminology
/// mapping (§8). Items referenced by clinical records are deactivated, never deleted (§6/§35).
/// </summary>
public sealed class ClinicalCatalogItem : AuditableEntity
{
    public Guid CatalogId { get; private set; }

    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public string? DescriptionEn { get; private set; }

    public string? DescriptionAr { get; private set; }

    public Guid? ParentId { get; private set; }

    /// <summary>Comma-separated search synonyms (e.g. "MI, Heart Attack").</summary>
    public string? SynonymsCsv { get; private set; }

    public string? StandardCode { get; private set; }

    public string? CodingSystem { get; private set; }

    public bool IsActive { get; private set; }

    public int DisplayOrder { get; private set; }

    public DateOnly? EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    private ClinicalCatalogItem()
    {
    }

    public static ClinicalCatalogItem Create(
        Guid catalogId,
        string code,
        string nameEn,
        string? nameAr = null,
        string? descriptionEn = null,
        string? descriptionAr = null,
        Guid? parentId = null,
        string? synonymsCsv = null,
        string? standardCode = null,
        string? codingSystem = null,
        int displayOrder = 0)
    {
        if (catalogId == Guid.Empty)
            throw new ArgumentException("Catalog is required.", nameof(catalogId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        return new ClinicalCatalogItem
        {
            CatalogId = catalogId,
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            DescriptionEn = Trimmed(descriptionEn),
            DescriptionAr = Trimmed(descriptionAr),
            ParentId = parentId,
            SynonymsCsv = Trimmed(synonymsCsv),
            StandardCode = Trimmed(standardCode),
            CodingSystem = Trimmed(codingSystem),
            DisplayOrder = displayOrder,
            IsActive = true,
        };
    }

    public void Update(
        string nameEn,
        string? nameAr,
        string? descriptionEn,
        string? descriptionAr,
        Guid? parentId,
        string? synonymsCsv,
        string? standardCode,
        string? codingSystem,
        int displayOrder,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        if (parentId == Id)
            throw new ArgumentException("An item cannot be its own parent.", nameof(parentId));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        DescriptionEn = Trimmed(descriptionEn);
        DescriptionAr = Trimmed(descriptionAr);
        ParentId = parentId;
        SynonymsCsv = Trimmed(synonymsCsv);
        StandardCode = Trimmed(standardCode);
        CodingSystem = Trimmed(codingSystem);
        DisplayOrder = displayOrder;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
