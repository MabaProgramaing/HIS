using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Medication master record for clinical ordering and prescribing (spec §29–31, policy §11):
/// clinicians pick from this catalog — medication names are never free-typed. Pharmacy remains
/// operational owner of dispensing and stock; this is the EMR's clinical vocabulary.
/// </summary>
public sealed class MedicationDefinition : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public string? GenericName { get; private set; }

    public string? BrandName { get; private set; }

    /// <summary>Dosage form, e.g. Tablet, Capsule, Syrup, Injection, Cream.</summary>
    public string? Form { get; private set; }

    /// <summary>Label strength, e.g. "500 mg", "250 mg/5 mL".</summary>
    public string? Strength { get; private set; }

    public string? DefaultRouteCode { get; private set; }

    public string? DefaultDoseUnitCode { get; private set; }

    /// <summary>Therapeutic class ("therapeutic-class" catalog, policy §16); <see cref="TherapeuticClass"/> keeps the text snapshot.</summary>
    public Guid? TherapeuticClassItemId { get; private set; }

    public string? TherapeuticClass { get; private set; }

    public bool IsHighAlert { get; private set; }

    public bool IsControlled { get; private set; }

    public string? SynonymsCsv { get; private set; }

    public string? StandardCode { get; private set; }

    public string? CodingSystem { get; private set; }

    public bool IsActive { get; private set; }

    public int DisplayOrder { get; private set; }

    private MedicationDefinition()
    {
    }

    public static MedicationDefinition Create(
        string code,
        string nameEn,
        string? nameAr = null,
        string? genericName = null,
        string? brandName = null,
        string? form = null,
        string? strength = null,
        string? defaultRouteCode = null,
        string? defaultDoseUnitCode = null,
        bool isHighAlert = false,
        bool isControlled = false,
        string? synonymsCsv = null,
        string? standardCode = null,
        string? codingSystem = null,
        Guid? therapeuticClassItemId = null,
        string? therapeuticClass = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        return new MedicationDefinition
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = Trimmed(nameAr),
            GenericName = Trimmed(genericName),
            BrandName = Trimmed(brandName),
            Form = Trimmed(form),
            Strength = Trimmed(strength),
            DefaultRouteCode = Trimmed(defaultRouteCode),
            DefaultDoseUnitCode = Trimmed(defaultDoseUnitCode),
            IsHighAlert = isHighAlert,
            IsControlled = isControlled,
            SynonymsCsv = Trimmed(synonymsCsv),
            StandardCode = Trimmed(standardCode),
            CodingSystem = Trimmed(codingSystem),
            TherapeuticClassItemId = therapeuticClassItemId,
            TherapeuticClass = Trimmed(therapeuticClass),
            IsActive = true,
        };
    }

    public void Update(
        string nameEn, string? nameAr, string? genericName, string? brandName, string? form,
        string? strength, string? defaultRouteCode, string? defaultDoseUnitCode,
        bool isHighAlert, bool isControlled, string? synonymsCsv,
        string? standardCode, string? codingSystem, int displayOrder,
        Guid? therapeuticClassItemId = null, string? therapeuticClass = null)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = Trimmed(nameAr);
        GenericName = Trimmed(genericName);
        BrandName = Trimmed(brandName);
        Form = Trimmed(form);
        Strength = Trimmed(strength);
        DefaultRouteCode = Trimmed(defaultRouteCode);
        DefaultDoseUnitCode = Trimmed(defaultDoseUnitCode);
        IsHighAlert = isHighAlert;
        IsControlled = isControlled;
        SynonymsCsv = Trimmed(synonymsCsv);
        StandardCode = Trimmed(standardCode);
        CodingSystem = Trimmed(codingSystem);
        TherapeuticClassItemId = therapeuticClassItemId;
        TherapeuticClass = Trimmed(therapeuticClass);
        DisplayOrder = displayOrder;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
