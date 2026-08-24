using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The top of the HR org hierarchy — a company or healthcare group that owns one or more <see cref="Facility"/> records.</summary>
public sealed class Organization : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public string? LegalName { get; private set; }

    public string? Country { get; private set; }

    public bool IsActive { get; private set; }

    private Organization()
    {
    }

    public static Organization Create(string code, string name, string? arabicName = null, string? legalName = null, string? country = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Organization code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Organization name is required.", nameof(name));

        return new Organization
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            LegalName = string.IsNullOrWhiteSpace(legalName) ? null : legalName.Trim(),
            Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, string? arabicName, string? legalName, string? country)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Organization name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        LegalName = string.IsNullOrWhiteSpace(legalName) ? null : legalName.Trim();
        Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
