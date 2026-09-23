using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A set of products that are interchangeable without a therapeutic decision -- the same molecule,
/// strength and dose form from different manufacturers (spec §5.2, §40). Reference data rather than
/// a code typed on each product (HIS-071): the group is named in both languages, can be retired,
/// and a product joins it by id, so two products can never disagree about the spelling of the group
/// they share.
/// </summary>
public sealed class MedicationSubstitutionGroup : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public bool IsActive { get; private set; }

    private MedicationSubstitutionGroup()
    {
    }

    public static MedicationSubstitutionGroup Create(string code, string nameEn, string? nameAr = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        var group = new MedicationSubstitutionGroup
        {
            Code = code.Trim().ToUpperInvariant(),
            IsActive = true,
        };

        group.Rename(nameEn, nameAr);

        return group;
    }

    public void Rename(string nameEn, string? nameAr)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("An English name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
