using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Procedure/surgery master record (spec §38–39, policy §2): the controlled vocabulary clinical
/// procedure documentation selects from. Carries the orchestration-relevant flags the policy's
/// ProcedureDefinition example lists (surgical, consent, OR, anesthesia, default duration).
/// </summary>
public sealed class ProcedureDefinition : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    /// <summary>Category label, e.g. "General Surgery", "Cardiology". Hierarchical categories live in the procedure-category catalog.</summary>
    public string? Category { get; private set; }

    public string? Specialty { get; private set; }

    public int? DefaultDurationMinutes { get; private set; }

    public bool IsSurgical { get; private set; }

    public bool RequiresAnesthesia { get; private set; }

    public bool RequiresOperatingRoom { get; private set; }

    public bool RequiresConsent { get; private set; }

    public string? SynonymsCsv { get; private set; }

    public string? StandardCode { get; private set; }

    public string? CodingSystem { get; private set; }

    public bool IsActive { get; private set; }

    public int DisplayOrder { get; private set; }

    private ProcedureDefinition()
    {
    }

    public static ProcedureDefinition Create(
        string code,
        string nameEn,
        string? nameAr = null,
        string? category = null,
        string? specialty = null,
        int? defaultDurationMinutes = null,
        bool isSurgical = false,
        bool requiresAnesthesia = false,
        bool requiresOperatingRoom = false,
        bool requiresConsent = false,
        string? synonymsCsv = null,
        string? standardCode = null,
        string? codingSystem = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        return new ProcedureDefinition
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            Category = Trimmed(category),
            Specialty = Trimmed(specialty),
            DefaultDurationMinutes = defaultDurationMinutes,
            IsSurgical = isSurgical,
            RequiresAnesthesia = requiresAnesthesia,
            RequiresOperatingRoom = requiresOperatingRoom,
            RequiresConsent = requiresConsent,
            SynonymsCsv = Trimmed(synonymsCsv),
            StandardCode = Trimmed(standardCode),
            CodingSystem = Trimmed(codingSystem),
            IsActive = true,
        };
    }

    public void Update(
        string nameEn, string? nameAr, string? category, string? specialty,
        int? defaultDurationMinutes, bool isSurgical, bool requiresAnesthesia,
        bool requiresOperatingRoom, bool requiresConsent, string? synonymsCsv,
        string? standardCode, string? codingSystem, int displayOrder)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        Category = Trimmed(category);
        Specialty = Trimmed(specialty);
        DefaultDurationMinutes = defaultDurationMinutes;
        IsSurgical = isSurgical;
        RequiresAnesthesia = requiresAnesthesia;
        RequiresOperatingRoom = requiresOperatingRoom;
        RequiresConsent = requiresConsent;
        SynonymsCsv = Trimmed(synonymsCsv);
        StandardCode = Trimmed(standardCode);
        CodingSystem = Trimmed(codingSystem);
        DisplayOrder = displayOrder;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
