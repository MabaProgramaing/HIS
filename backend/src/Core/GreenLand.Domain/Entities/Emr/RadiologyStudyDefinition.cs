using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Radiology service catalog record (spec §36–37, policy §13): imaging orders select a study from
/// this catalog with its modality, body region and contrast requirement, referencing it by id.
/// </summary>
public sealed class RadiologyStudyDefinition : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>Modality, e.g. XR, CT, MRI, US, MMG.</summary>
    public string Modality { get; private set; } = null!;

    public string? BodyRegion { get; private set; }

    public bool RequiresContrast { get; private set; }

    public string? SynonymsCsv { get; private set; }

    public string? StandardCode { get; private set; }

    public string? CodingSystem { get; private set; }

    public bool IsActive { get; private set; }

    public int DisplayOrder { get; private set; }

    private RadiologyStudyDefinition()
    {
    }

    public static RadiologyStudyDefinition Create(
        string code,
        string nameEn,
        string modality,
        string? nameAr = null,
        string? bodyRegion = null,
        bool requiresContrast = false,
        string? synonymsCsv = null,
        string? standardCode = null,
        string? codingSystem = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        if (string.IsNullOrWhiteSpace(modality))
            throw new ArgumentException("Modality is required.", nameof(modality));

        return new RadiologyStudyDefinition
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            Modality = modality.Trim().ToUpperInvariant(),
            NameAr = Trimmed(nameAr),
            BodyRegion = Trimmed(bodyRegion),
            RequiresContrast = requiresContrast,
            SynonymsCsv = Trimmed(synonymsCsv),
            StandardCode = Trimmed(standardCode),
            CodingSystem = Trimmed(codingSystem),
            IsActive = true,
        };
    }

    public void Update(
        string nameEn, string? nameAr, string modality, string? bodyRegion, bool requiresContrast,
        string? synonymsCsv, string? standardCode, string? codingSystem, int displayOrder)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        if (string.IsNullOrWhiteSpace(modality))
            throw new ArgumentException("Modality is required.", nameof(modality));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        Modality = modality.Trim().ToUpperInvariant();
        BodyRegion = Trimmed(bodyRegion);
        RequiresContrast = requiresContrast;
        SynonymsCsv = Trimmed(synonymsCsv);
        StandardCode = Trimmed(standardCode);
        CodingSystem = Trimmed(codingSystem);
        DisplayOrder = displayOrder;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
