using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Header row for one generic clinical reference catalog (allergens, routes, frequencies,
/// dose units, reason-code families, wound types, …). New catalogs are configuration, not code
/// (structured-data policy §31): administrators create a catalog and fill its items without a
/// deployment. Concepts with real domain fields get dedicated definition entities instead
/// (DiagnosisDefinition, MedicationDefinition, ProcedureDefinition, LabTestDefinition,
/// RadiologyStudyDefinition).
/// </summary>
public sealed class ClinicalCatalog : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public string? Description { get; private set; }

    /// <summary>System catalogs are seeded and referenced by EMR forms; they cannot be deactivated from the admin screen.</summary>
    public bool IsSystem { get; private set; }

    public bool IsActive { get; private set; }

    private ClinicalCatalog()
    {
    }

    public static ClinicalCatalog Create(string code, string nameEn, string? nameAr, string? description, bool isSystem = false)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        return new ClinicalCatalog
        {
            Code = code.Trim().ToLowerInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsSystem = isSystem,
            IsActive = true,
        };
    }

    public void Update(string nameEn, string? nameAr, string? description)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Deactivate()
    {
        if (IsSystem)
            throw new InvalidOperationException("System catalogs cannot be deactivated.");

        IsActive = false;
    }

    public void Activate() => IsActive = true;
}
