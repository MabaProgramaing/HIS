using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.FacilityLayout;

/// <summary>A hospital building, as its architectural plans describe it.</summary>
public sealed class FacilityBuilding : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    /// <summary>Where the plans came from (sheet set, revision, date) -- the layout is only as good as its source.</summary>
    public string? Source { get; private set; }

    public bool IsActive { get; private set; }

    private FacilityBuilding()
    {
    }

    public static FacilityBuilding Create(string code, string nameEn, string nameAr, string? source = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameAr))
            throw new ArgumentException("English and Arabic names are required.", nameof(nameEn));

        return new FacilityBuilding
        {
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = nameAr.Trim(),
            Source = string.IsNullOrWhiteSpace(source) ? null : source.Trim(),
            IsActive = true,
        };
    }
}
