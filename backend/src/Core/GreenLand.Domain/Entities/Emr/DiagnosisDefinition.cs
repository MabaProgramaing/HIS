using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Master diagnosis terminology record (spec §17/§78, policy §8): internal code plus an optional
/// external standard mapping (e.g. ICD), bilingual names, synonyms and a chapter/category label.
/// Clinical diagnoses reference this by id and keep code/name snapshots (policy §7).
/// </summary>
public sealed class DiagnosisDefinition : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public string? Chapter { get; private set; }

    public string? SynonymsCsv { get; private set; }

    public string? StandardCode { get; private set; }

    public string? CodingSystem { get; private set; }

    public string? CodingSystemVersion { get; private set; }

    public bool IsActive { get; private set; }

    public int DisplayOrder { get; private set; }

    private DiagnosisDefinition()
    {
    }

    public static DiagnosisDefinition Create(
        string code,
        string nameEn,
        string? nameAr = null,
        string? chapter = null,
        string? synonymsCsv = null,
        string? standardCode = null,
        string? codingSystem = null,
        string? codingSystemVersion = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        return new DiagnosisDefinition
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            Chapter = Trimmed(chapter),
            SynonymsCsv = Trimmed(synonymsCsv),
            StandardCode = Trimmed(standardCode),
            CodingSystem = Trimmed(codingSystem),
            CodingSystemVersion = Trimmed(codingSystemVersion),
            IsActive = true,
        };
    }

    public void Update(
        string nameEn, string? nameAr, string? chapter, string? synonymsCsv,
        string? standardCode, string? codingSystem, string? codingSystemVersion, int displayOrder)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        Chapter = Trimmed(chapter);
        SynonymsCsv = Trimmed(synonymsCsv);
        StandardCode = Trimmed(standardCode);
        CodingSystem = Trimmed(codingSystem);
        CodingSystemVersion = Trimmed(codingSystemVersion);
        DisplayOrder = displayOrder;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
