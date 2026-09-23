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

    /// <summary>
    /// True when this code is specific enough to stand on a claim on its own. ICD-10 is a tree:
    /// "E11" (type 2 diabetes) is a category heading that groups its children, while "E11.9" (type 2
    /// diabetes without complications) is what a coder actually submits. Both belong in the picker —
    /// a clinician often means the category — but billing must be able to tell them apart, and a
    /// rejected claim is an expensive way to discover the difference.
    ///
    /// Codes entered by hand default to billable: a hospital adding one row means it to be usable.
    /// </summary>
    public bool IsBillable { get; private set; }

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
        string? codingSystemVersion = null,
        bool isBillable = true)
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
            IsBillable = isBillable,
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
