using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Inpatient ward (spec §8). Deactivate, never delete (policy §35) — admissions and transfer history keep referencing it.</summary>
public sealed class Ward : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? NameAr { get; private set; }

    public bool IsActive { get; private set; }

    private Ward()
    {
    }

    public static Ward Create(string code, string nameEn, string? nameAr = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Name is required.", nameof(nameEn));

        return new Ward
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim(),
            IsActive = true,
        };
    }

    public void Update(string nameEn, string? nameAr)
    {
        if (string.IsNullOrWhiteSpace(nameEn))
            throw new ArgumentException("Name is required.", nameof(nameEn));

        NameEn = nameEn.Trim();
        NameAr = string.IsNullOrWhiteSpace(nameAr) ? null : nameAr.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
